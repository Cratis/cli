// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Cratis.Cli.Commands.Build;

/// <summary>
/// Serves the model APIs coding agents speak (OpenAI chat completions and the Anthropic messages API) at an address on this
/// machine, and runs every call through Studio's AI gateway for the slice being built. The organization's providers answer, so
/// Studio counts the tokens, applies its pooling and limits, and no model credential is kept on this machine. The address is
/// reachable only from this machine and needs a random token the agent is given in its environment.
/// </summary>
public sealed class StudioAiBridge : IAsyncDisposable
{
    internal const string TokenPrefix = "cratis-build-ai-";

    readonly Lock _binding = new();
    readonly HttpListener _listener = new();
    readonly StudioBuilderClient _client;
    readonly Action<string> _log;
    readonly CancellationTokenSource _stop = new();
    readonly Task _serving;
    readonly BridgeRequestBodies _bodies;
    volatile ActiveBuild? _active;

    StudioAiBridge(StudioBuilderClient client, int port, Action<string> log, BridgeRequestBodies bodies)
    {
        _client = client;
        _log = log;
        _bodies = bodies;
        Url = $"http://127.0.0.1:{port}";
        _listener.Prefixes.Add($"{Url}/");
        _listener.Start();
        _serving = Serve();
    }

    /// <summary>Gets the address the bridge is served at.</summary>
    public string Url { get; }

    /// <summary>
    /// Starts the bridge.
    /// </summary>
    /// <param name="client">The connection to Studio.</param>
    /// <param name="log">Where the bridge writes what it is doing.</param>
    /// <returns>The bridge.</returns>
    public static StudioAiBridge Start(StudioBuilderClient client, Action<string> log) => Start(client, log, new());

    /// <summary>
    /// Binds the bridge to the slice being built, so the agent's calls are made for that slice's lease. Passing
    /// <see langword="null"/> ends it: a call made after the build is refused.
    /// </summary>
    /// <param name="sliceId">The slice, or <see langword="null"/>.</param>
    /// <param name="orderId">The order being built.</param>
    public void Bind(string? sliceId, string? orderId) => Bind(sliceId, orderId, CancellationToken.None);

    /// <summary>
    /// Gets the environment that points an agent, or a generator that calls a model, at the bridge.
    /// </summary>
    /// <returns>The environment values.</returns>
    public IReadOnlyDictionary<string, string> Environment()
    {
        var token = Token();
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ANTHROPIC_BASE_URL"] = Url,
            ["ANTHROPIC_AUTH_TOKEN"] = token,
            ["ANTHROPIC_API_KEY"] = token,
            ["OPENAI_BASE_URL"] = $"{Url}/v1",
            ["OPENAI_API_KEY"] = token,
            ["STUDIO_AI_URL"] = $"{Url}/v1",
            ["STUDIO_AI_TOKEN"] = token
        };
    }

    /// <summary>Gets the active agent token, or an empty string when no lease is active.</summary>
    /// <returns>The token.</returns>
    public string Token() => _active is { Cancellation.IsCancellationRequested: false } active ? active.Credential : string.Empty;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        Bind(null, null);
        _listener.Close();
        try
        {
            await _serving;
        }
        catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException or OperationCanceledException)
        {
        }

        _stop.Dispose();
    }

    internal static StudioAiBridge Start(StudioBuilderClient client, Action<string> log, BridgeRequestBodies bodies) => new(client, FreePort(), log, bodies);

    internal void Bind(string? sliceId, string? orderId, CancellationToken lease)
    {
        ActiveBuild? retired;
        lock (_binding)
        {
            retired = _active;
            _active = sliceId is not null && orderId is not null && !_stop.IsCancellationRequested
                ? new(sliceId, orderId, TokenPrefix + StudioCredentials.NewToken(), CancellationTokenSource.CreateLinkedTokenSource(lease, _stop.Token))
                : null;
        }

        if (retired is null) return;
        using var scope = retired.Scope;
        scope.Cancel();
    }

    static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    static JsonObject Error(string message) => new() { ["error"] = new JsonObject { ["message"] = message, ["type"] = "studio_ai_gateway" } };

    static async Task Write(HttpListenerContext context, int status, JsonObject body)
    {
        var bytes = Encoding.UTF8.GetBytes(body.ToJsonString());
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";
        context.Response.ContentLength64 = bytes.Length;
        await context.Response.OutputStream.WriteAsync(bytes);
    }

    static Task WriteEarly(HttpListenerContext context, int status, JsonObject body)
    {
        if (context.Request.HasEntityBody) context.Response.KeepAlive = false;
        return Write(context, status, body);
    }

    static async Task Stream(HttpListenerContext context, IEnumerable<(string? Event, string Data)> events, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var response = context.Response;
        response.StatusCode = 200;
        response.ContentType = "text/event-stream";
        response.SendChunked = true;
        response.Headers["Cache-Control"] = "no-cache";
        try
        {
            foreach (var (name, data) in events)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var frame = name is null ? $"data: {data}\n\n" : $"event: {name}\ndata: {data}\n\n";
                var bytes = Encoding.UTF8.GetBytes(frame);
                await response.OutputStream.WriteAsync(bytes.AsMemory(), cancellationToken).AsTask().WaitAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The headers may already be on the wire; end the stream rather than sending another status.
            response.Abort();
        }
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

            _ = Task.Run(() => Answer(context));
        }
    }

    async Task Answer(HttpListenerContext context)
    {
        ActiveBuild? active = null;
        try
        {
            active = Authenticate(context.Request);
            if (active is null)
            {
                await WriteEarly(context, 401, Error("The request carries no valid token."));
                return;
            }

            var path = context.Request.Url?.AbsolutePath.TrimEnd('/') ?? string.Empty;
            if (context.Request.HttpMethod == "GET" && path == "/v1/models")
            {
                await WriteEarly(context, 200, new JsonObject { ["object"] = "list", ["data"] = new JsonArray(new JsonObject { ["id"] = "studio", ["object"] = "model", ["owned_by"] = "studio" }) });
                return;
            }

            if (context.Request.HttpMethod != "POST" || path is not ("/v1/chat/completions" or "/v1/messages"))
            {
                await WriteEarly(context, 404, Error("Studio's AI bridge answers /v1/chat/completions and /v1/messages."));
                return;
            }

            await _bodies.Run(context, body => AnswerPost(context, active, body, path == "/v1/messages"), active.Cancellation);
        }
        catch (OperationCanceledException) when (active is not null && (active.Cancellation.IsCancellationRequested || !ReferenceEquals(active, _active)))
        {
            BridgeRequestBodies.Refuse(context.Response, HttpStatusCode.Conflict);
        }
        catch (Exception exception) when (exception is System.Text.Json.JsonException or HttpListenerException or IOException or OperationCanceledException)
        {
            _log(BuildRedaction.RedactBridgeTokens($"The AI bridge could not answer a call: {exception.Message}"));
            try
            {
                await WriteEarly(context, 500, Error(exception.Message));
            }
            catch (Exception inner) when (inner is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
            }
        }
        finally
        {
            try
            {
                context.Response.Close();
            }
            catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException)
            {
            }
        }
    }

    async Task AnswerPost(HttpListenerContext context, ActiveBuild active, string body, bool anthropic)
    {
        if (JsonNode.Parse(body) is not JsonObject request)
        {
            await Write(context, 400, Error("The request is not a JSON object."));
            return;
        }

        await Complete(context, request, active, anthropic);
    }

    async Task Complete(HttpListenerContext context, JsonObject request, ActiveBuild active, bool anthropic)
    {
        var model = (request["model"] as JsonValue)?.TryGetValue<string>(out var asked) == true ? asked : "studio";
        var gateway = anthropic ? StudioAiTranslation.FromAnthropic(request, active.OrderId) : StudioAiTranslation.FromOpenAi(request, active.OrderId);
        var (status, answer) = await Forward(active, gateway);
        active.Cancellation.ThrowIfCancellationRequested();
        if (status != HttpStatusCode.OK)
        {
            var reason = answer["reason"]?.GetValue<string>() ?? $"Studio answered {(int)status}.";
            _log(BuildRedaction.RedactBridgeTokens($"Studio's AI gateway refused a call: {reason}"));
            await Write(context, (int)status, Error(reason));
            return;
        }

        var wantsStream = request["stream"] is JsonValue stream && stream.TryGetValue<bool>(out var streaming) && streaming;
        if (anthropic)
        {
            var message = StudioAiTranslation.ToAnthropic(answer, model);
            if (wantsStream) await Stream(context, StudioAiTranslation.AnthropicStream(message).Select(entry => ((string?)entry.Event, entry.Data)), active.Cancellation);
            else await Write(context, 200, message);
        }
        else
        {
            var completion = StudioAiTranslation.ToOpenAi(answer, model);
            if (wantsStream) await Stream(context, StudioAiTranslation.OpenAiStream(completion).Select(data => ((string?)null, data)), active.Cancellation);
            else await Write(context, 200, completion);
        }
    }

    Task<(HttpStatusCode Status, JsonObject Answer)> Forward(ActiveBuild active, JsonObject gateway)
    {
        lock (_binding)
        {
            if (!ReferenceEquals(active, _active)) throw new OperationCanceledException(active.Cancellation);
            active.Cancellation.ThrowIfCancellationRequested();
            return _client.Chat(active.SliceId, gateway, active.Cancellation);
        }
    }

    ActiveBuild? Authenticate(HttpListenerRequest request)
    {
        var active = _active;
        var presented = request.Headers["x-api-key"] ?? request.Headers["Authorization"]?.Replace("Bearer ", string.Empty, StringComparison.OrdinalIgnoreCase);
        return active is { Cancellation.IsCancellationRequested: false } && presented is not null &&
            CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(presented.Trim()), Encoding.UTF8.GetBytes(active.Credential))
            ? active
            : null;
    }

    sealed record ActiveBuild(string SliceId, string OrderId, string Credential, CancellationTokenSource Scope)
    {
        public CancellationToken Cancellation { get; } = Scope.Token;
    }
}
