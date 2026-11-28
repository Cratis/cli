// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.IO.Pipes;
using System.Text;
using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.Commands.Studio;

/// <summary>A builder-owned session endpoint; the agent can submit RPCs but cannot choose a vault, grant, or approval.</summary>
internal sealed class StudioAgentPipe : IAsyncDisposable
{
    readonly CancellationTokenSource _stop = new();
    readonly NamedPipeServerStream _pipe;
    readonly Task _serving;

    internal StudioAgentPipe(Func<JsonObject, CancellationToken, Task<JsonObject?>> dispatch)
    {
        _pipe = new NamedPipeServerStream(Address(Id), PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        _serving = Serve(dispatch);
    }

    internal Guid Id { get; } = Guid.NewGuid();

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        try
        {
            await _serving;
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
        }
        finally
        {
            await _pipe.DisposeAsync();
            _stop.Dispose();
        }
    }

    internal static string Address(Guid id) => OperatingSystem.IsWindows() ? $"cratis-studio-{id:N}" : $"/tmp/cratis-studio-{id:N}";

    static async Task Exchange(Stream stream, Func<JsonObject, CancellationToken, Task<JsonObject?>> dispatch, CancellationToken cancellationToken)
    {
        using var input = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        await using var output = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
        var reader = new DirectMcpBoundedReader(input, 1024 * 1024);
        while (await reader.ReadLine(cancellationToken) is { } line)
        {
            if (JsonNode.Parse(line) is not JsonObject rpc) return;
            var response = await dispatch(rpc, cancellationToken);
            if (response is not null) await output.WriteLineAsync(response.ToJsonString().AsMemory(), cancellationToken);
        }
    }

    async Task Serve(Func<JsonObject, CancellationToken, Task<JsonObject?>> dispatch)
    {
        while (!_stop.IsCancellationRequested)
        {
            await _pipe.WaitForConnectionAsync(_stop.Token);
            try
            {
                await Exchange(_pipe, dispatch, _stop.Token);
            }
            catch (Exception ex) when (ex is IOException or JsonException or DirectMcpMessageTooLarge)
            {
                // The agent closed its transport. A resumed agent can reconnect to this session only.
            }
            _pipe.Disconnect();
        }
    }
}
