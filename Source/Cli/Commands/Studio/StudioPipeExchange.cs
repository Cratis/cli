// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Multiplexes one agent connection, cancelling only the request named by the agent.</summary>
/// <param name="dispatch">The host's admission-checked RPC dispatcher.</param>
internal sealed class StudioPipeExchange(Func<JsonObject, CancellationToken, Task<JsonObject?>> dispatch)
{
    readonly ConcurrentDictionary<string, DirectMcpRequest> _requests = new(StringComparer.Ordinal);

    internal async Task Run(TextReader input, TextWriter output, CancellationToken cancellationToken)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var writes = new SemaphoreSlim(1);
        await Pump(input, output, writes, lifetime);
    }

    async Task Pump(TextReader input, TextWriter output, SemaphoreSlim writes, CancellationTokenSource lifetime)
    {
        var pending = new List<Task>();
        var reader = new DirectMcpBoundedReader(input, 1024 * 1024);
        try
        {
            while (await reader.ReadLine(lifetime.Token) is { } line)
            {
                foreach (var finished in pending.Where(task => task.IsCompleted).ToArray())
                {
                    pending.Remove(finished);
                    await finished;
                }
                if (JsonNode.Parse(line) is not JsonObject rpc) break;
                if (await Cancel(rpc)) continue;
                if (pending.Count >= 128) throw new IOException("Studio agent exceeded its in-flight request limit.");
                pending.Add(Forward(rpc, output, writes, lifetime.Token));
            }
        }
        finally
        {
            await lifetime.CancelAsync();
            await Task.WhenAll(pending);
        }
    }

    async Task<bool> Cancel(JsonObject rpc)
    {
        if (rpc["method"]?.ToString() != "notifications/cancelled") return false;
        var key = (rpc["params"] as JsonObject)?["requestId"]?.ToJsonString();
        if (key is not null && _requests.TryGetValue(key, out var request)) await request.Cancel();
        return true;
    }

    async Task Forward(JsonObject rpc, TextWriter output, SemaphoreSlim writes, CancellationToken cancellationToken)
    {
        using var call = new DirectMcpRequest(CancellationTokenSource.CreateLinkedTokenSource(cancellationToken));
        var key = rpc["id"]?.ToJsonString();
        if (key is not null && !_requests.TryAdd(key, call)) throw new IOException("Duplicate agent request id.");
        try
        {
            var answer = await dispatch(rpc, call.Token);
            if (answer is null) return;
            await writes.WaitAsync(call.Token);
            try
            {
                await output.WriteLineAsync(answer.ToJsonString().AsMemory(), call.Token);
            }
            finally
            {
                writes.Release();
            }
        }
        catch (OperationCanceledException) when (call.Token.IsCancellationRequested)
        {
        }
        finally
        {
            if (key is not null) _requests.TryRemove(key, out _);
        }
    }
}
