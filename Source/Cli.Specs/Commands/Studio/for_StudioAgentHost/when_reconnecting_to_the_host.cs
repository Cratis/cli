// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.IO.Pipes;
using System.Text.Json.Nodes;

namespace Cratis.Cli.Commands.Studio.for_StudioAgentHost;

public class when_reconnecting_to_the_host
{
    [Fact]
    public async Task should_serve_the_next_agent_after_an_unfinished_call()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var host = new StudioAgentPipe(async (message, token) =>
        {
            if (message["id"]!.GetValue<int>() == 1)
            {
                started.SetResult();
                await Task.Delay(Timeout.Infinite, token);
            }
            return message;
        });
        async Task<NamedPipeClientStream> Connect()
        {
            var stream = new NamedPipeClientStream(".", StudioAgentPipe.Address(host.Id), PipeDirection.InOut, PipeOptions.Asynchronous);
            await stream.ConnectAsync(timeout.Token);
            return stream;
        }
        await using (var first = await Connect())
        {
            await first.WriteAsync("{\"id\":1}\n"u8.ToArray(), timeout.Token);
            await started.Task.WaitAsync(timeout.Token);
        }
        await using var next = await Connect();
        await next.WriteAsync("{\"id\":2}\n"u8.ToArray(), timeout.Token);
        using var reader = new StreamReader(next);
        JsonNode.Parse((await reader.ReadLineAsync(timeout.Token))!)!["id"]!.GetValue<int>().ShouldEqual(2);
    }
}
