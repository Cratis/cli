// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Cratis.Cli.Commands.Build;

/// <summary>
/// Serves a local MCP server that speaks over standard input and output at an address on this machine, for an agent that only
/// connects to MCP servers over HTTP (Copilot CLI refuses every stdio server a client hands it). Each request is answered with
/// one JSON response; the address is reachable only from this machine and needs a random token the agent is given in the session.
/// </summary>
public sealed class McpHttpBridge : IAsyncDisposable
{
    static readonly TimeSpan _grace = TimeSpan.FromSeconds(2);
    readonly HttpListener _listener = new();
    readonly ConcurrentDictionary<string, TaskCompletionSource<string>> _waiting = new();
    readonly Lock _state = new();
    readonly ConcurrentDictionary<Task, byte> _answering = new();
    readonly SemaphoreSlim _writing = new(1, 1);
    readonly CancellationTokenSource _stop = new();
    readonly Process _server;
    readonly string _token;
    readonly Task _serving;
    readonly Task _reading;
    readonly BridgeRequestBodies _bodies;
    IOException? _terminal;

    McpHttpBridge(Process server, int port, string token, BridgeRequestBodies bodies)
    {
        _server = server;
        _token = token;
        _bodies = bodies;
        Url = $"http://127.0.0.1:{port}/mcp/";
        _listener.Prefixes.Add(Url);
        _listener.Start();
        _reading = Read();
        _serving = Serve();
    }

    /// <summary>Gets the address the server is served at.</summary>
    public string Url { get; }

    internal bool HasPendingRequests => !_waiting.IsEmpty;

    /// <summary>
    /// Starts the local server and serves it.
    /// </summary>
    /// <param name="command">The command that starts the server.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <param name="workingDirectory">Where it runs.</param>
    /// <returns>The bridge.</returns>
    /// <exception cref="InvalidOperationException">The server could not be started.</exception>
    public static McpHttpBridge Start(string command, IReadOnlyList<string> arguments, string workingDirectory) =>
        Start(command, arguments, workingDirectory, new());

    /// <summary>
    /// Gets the identifier of a JSON-RPC message as text, or <see langword="null"/> for a notification.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns>The identifier.</returns>
    public static string? IdOf(JsonNode? message) => message?["id"] is JsonValue id ? id.ToJsonString() : null;

    /// <summary>
    /// Describes the bridged server for a session: the same name and tools, reached over HTTP with the bridge's token.
    /// </summary>
    /// <param name="tool">The local server.</param>
    /// <returns>The server as the agent reaches it.</returns>
    public BuildAgentTool Describe(BuildAgentTool tool) => tool with { Command = null, Arguments = [], Url = Url, BearerToken = _token };

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        Terminate(new IOException("The MCP bridge was disposed."));

        // Let the requests that were waiting say so to the agent before the connections go.
        try
        {
            await Task.WhenAll(_answering.Keys).WaitAsync(_grace, TimeProvider.System);
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
        {
            // Whatever is still answering is cut off below.
        }

        await _stop.CancelAsync();
        _listener.Close();
        using var grace = new CancellationTokenSource(_grace);
        try
        {
            // Closing the input can block behind a write the server never reads, so it is bounded like the wait for exit.
            await Task.Run(_server.StandardInput.Close, grace.Token).WaitAsync(grace.Token);
        }
        catch (Exception exception) when (exception is OperationCanceledException or InvalidOperationException or IOException)
        {
            // However closing went, whether the server is still running is decided by the wait below.
        }

        try
        {
            await _server.WaitForExitAsync(grace.Token);
        }
        catch (OperationCanceledException)
        {
            Kill();
        }
        catch (InvalidOperationException)
        {
            // The server already exited.
        }

        try
        {
            await Task.WhenAll(_serving, _reading).WaitAsync(_grace, TimeProvider.System);
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
        {
            Kill();
        }

        _server.Dispose();
        _writing.Dispose();
        _stop.Dispose();
    }

    internal static McpHttpBridge Start(string command, IReadOnlyList<string> arguments, string workingDirectory, BridgeRequestBodies bodies)
    {
        var start = BuildChildEnvironment.Start(command, arguments, workingDirectory, null);
        var server = Process.Start(start) ?? throw new InvalidOperationException($"{command} could not be started.");
        server.ErrorDataReceived += (_, _) => { };
        server.BeginErrorReadLine();
        return new(server, FreePort(), Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_'), bodies);
    }

    static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    async Task Read()
    {
        try
        {
            await ReadLines();
        }
        finally
        {
            // End of output, a failed read and a stopped server all end the same way: nobody waiting now or later is left hanging.
            Terminate(new IOException("The MCP server stopped."));
        }
    }

    async Task ReadLines()
    {
        while (await _server.StandardOutput.ReadLineAsync(_stop.Token).AsTask().ContinueWith(task => task.IsCompletedSuccessfully ? task.Result : null, TaskScheduler.Default) is { } line)
        {
            JsonNode? message;
            try
            {
                message = JsonNode.Parse(line);
            }
            catch (System.Text.Json.JsonException)
            {
                continue;
            }

            // Only responses go back; what the server sends on its own (logging, progress) has no request waiting for it.
            if (message?["method"] is null) Complete(IdOf(message), line);
        }
    }

    void Terminate(IOException reason)
    {
        TaskCompletionSource<string>[] pending;
        lock (_state)
        {
            _terminal ??= reason;
            pending = [.. _waiting.Values];
            _waiting.Clear();
        }

        foreach (var waiting in pending) waiting.TrySetException(_terminal);
    }

    void Kill()
    {
        try
        {
            _server.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // The server already exited.
        }
    }

    void Complete(string? id, string response)
    {
        if (id is not null && _waiting.TryRemove(id, out var waiting)) waiting.TrySetResult(response);
    }

    async Task Serve()
    {
        while (!_stop.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                return;
            }

            var answering = Task.Run(() => Answer(context));
            _answering.TryAdd(answering, 0);
            _ = answering.ContinueWith(done => _answering.TryRemove(done, out _), TaskScheduler.Default);
        }
    }

    async Task Answer(HttpListenerContext context)
    {
        var response = context.Response;
        try
        {
            if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(context.Request.Headers["Authorization"] ?? string.Empty), Encoding.UTF8.GetBytes($"Bearer {_token}")))
            {
                BridgeRequestBodies.Refuse(response, HttpStatusCode.Unauthorized);
                return;
            }

            if (context.Request.HttpMethod == "DELETE")
            {
                if (context.Request.HasEntityBody) response.KeepAlive = false;
                response.StatusCode = (int)HttpStatusCode.OK;
                return;
            }

            if (context.Request.HttpMethod != "POST")
            {
                // No stream of messages from the server: every answer comes with its request.
                BridgeRequestBodies.Refuse(response, HttpStatusCode.MethodNotAllowed);
                return;
            }

            await _bodies.Run(context, body => AnswerPost(response, body), _stop.Token);
        }
        catch (TimeoutException)
        {
            BridgeRequestBodies.Refuse(response, HttpStatusCode.GatewayTimeout);
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or ObjectDisposedException or System.Text.Json.JsonException or HttpListenerException)
        {
            BridgeRequestBodies.Refuse(response, HttpStatusCode.BadGateway);
        }
        finally
        {
            try
            {
                response.Close();
            }
            catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException)
            {
                // The agent went away.
            }
        }
    }

    async Task AnswerPost(HttpListenerResponse response, string body)
    {
        var answer = await Forward(body);
        if (answer is null)
        {
            response.StatusCode = (int)HttpStatusCode.Accepted;
            return;
        }

        var bytes = Encoding.UTF8.GetBytes(answer);
        response.StatusCode = (int)HttpStatusCode.OK;
        response.ContentType = "application/json";
        await response.OutputStream.WriteAsync(bytes, _stop.Token);
    }

    async Task<string?> Forward(string body)
    {
        var node = JsonNode.Parse(body);
        var messages = node is JsonArray batch ? [.. batch] : new List<JsonNode?> { node };
        var answers = new List<(string Id, TaskCompletionSource<string> Waiting)>();
        try
        {
            foreach (var message in messages) await Send(message, answers);
            if (answers.Count == 0) return null;
            using var timer = new CancellationTokenSource(_bodies.ResponseDeadline, _bodies.Clock);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token, timer.Token);
            var lines = await Task.WhenAll(answers.Select(answer => answer.Waiting.Task)).WaitAsync(deadline.Token).WithDeadline(timer);
            return node is JsonArray ? $"[{string.Join(',', lines)}]" : lines[0];
        }
        catch
        {
            // Whatever ended this request, nothing it registered stays behind for a later one to trip over.
            foreach (var (id, waiting) in answers) _waiting.TryRemove(new KeyValuePair<string, TaskCompletionSource<string>>(id, waiting));
            throw;
        }
    }

    async Task Send(JsonNode? message, List<(string Id, TaskCompletionSource<string> Waiting)> answers)
    {
        using var timer = new CancellationTokenSource(_bodies.WriteDeadline, _bodies.Clock);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token, timer.Token);
        ThrowIfTerminal();
        try
        {
            await _writing.WaitAsync(deadline.Token).WithDeadline(timer);
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            throw new IOException("The MCP bridge was disposed.");
        }

        try
        {
            // Another write may have made the bridge terminal while this one waited for the lock.
            ThrowIfTerminal();
            Track(message, answers);
            await WriteLine(message!.ToJsonString(), deadline, timer);
        }
        finally
        {
            _writing.Release();
        }
    }

    async Task WriteLine(string line, CancellationTokenSource deadline, CancellationTokenSource timer)
    {
        try
        {
            // The write itself may not be interrupted by cancellation, so the wait for it is abandoned at the deadline. The
            // stream is then in an unknown state and the server is treated as gone.
            await Write(line, deadline.Token).WaitAsync(deadline.Token).WithDeadline(timer);
        }
        catch (Exception exception) when (exception is IOException or TimeoutException or ObjectDisposedException)
        {
            Terminate(new IOException("The MCP server stopped accepting requests.", exception));
            throw;
        }
    }

    async Task Write(string line, CancellationToken cancellationToken)
    {
        await _server.StandardInput.WriteLineAsync(line.AsMemory(), cancellationToken);
        await _server.StandardInput.FlushAsync(cancellationToken);
    }

    void ThrowIfTerminal()
    {
        lock (_state)
        {
            if (_terminal is not null) throw new IOException(_terminal.Message, _terminal);
        }
    }

    void Track(JsonNode? message, List<(string Id, TaskCompletionSource<string> Waiting)> answers)
    {
        if (message?["method"] is null) return;
        if (IdOf(message) is not { } id) return;
        var waiting = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        // Registering and the terminal transition exclude each other, so a waiter is either completed by it or never added.
        lock (_state)
        {
            if (_terminal is not null) throw new IOException(_terminal.Message, _terminal);
            if (!_waiting.TryAdd(id, waiting)) throw new IOException("Duplicate MCP request id.");
        }

        answers.Add((id, waiting));
    }
}
