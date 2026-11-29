// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Multiplexes one agent connection without coupling request or notification lifetimes.</summary>
/// <param name="dispatch">The host's admission-checked RPC dispatcher.</param>
internal sealed class StudioPipeExchange(Func<JsonObject, CancellationToken, Task<JsonObject?>> dispatch)
{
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
                if (rpc["method"]?.ToString() == "notifications/cancelled") continue;
                if (pending.Count >= 128) throw new IOException("Studio agent exceeded its in-flight request limit.");
                pending.Add(Forward(rpc, output, writes, lifetime.Token));
            }
        }
        finally
        {
            await lifetime.CancelAsync();
            try
            {
                await Task.WhenAll(pending);
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
            {
                // EOF ends this agent session, not the listener.
            }
        }
    }

    async Task Forward(JsonObject rpc, TextWriter output, SemaphoreSlim writes, CancellationToken cancellationToken)
    {
        var answer = await dispatch(rpc, cancellationToken);
        if (answer is null) return;
        await writes.WaitAsync(cancellationToken);
        try
        {
            await output.WriteLineAsync(answer.ToJsonString().AsMemory(), cancellationToken);
        }
        finally
        {
            writes.Release();
        }
    }
}
