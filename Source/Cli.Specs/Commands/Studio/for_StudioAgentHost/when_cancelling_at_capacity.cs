// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Cli.Commands.Studio.for_StudioAgentHost;

public class when_cancelling_at_capacity
{
    [Fact]
    public async Task should_deliver_all_outstanding_answers()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var requests = Enumerable.Range(0, 128).Select(id => new JsonObject { ["id"] = id }.ToJsonString());
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var output = new AgentOutput();
        using var input = new AgentInput(string.Join('\n', requests) + "\n{\"method\":\"notifications/cancelled\",\"params\":{\"requestId\":0}}\n", release, output.Finished.Task);
        var exchange = new StudioPipeExchange(async (message, token) =>
        {
            await release.Task.WaitAsync(token);
            return message;
        });
        await exchange.Run(input, output, timeout.Token);
        output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => JsonNode.Parse(line)!["id"]!.GetValue<int>()).Order().SequenceEqual(Enumerable.Range(0, 128)).ShouldBeTrue();
    }

    sealed class AgentOutput : StringWriter
    {
        int _answers;
        public TaskCompletionSource Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async Task WriteLineAsync(ReadOnlyMemory<char> buffer, CancellationToken cancellationToken = default)
        {
            await base.WriteLineAsync(buffer, cancellationToken);
            if (++_answers == 128) Finished.SetResult();
        }
    }

    sealed class AgentInput(string messages, TaskCompletionSource release, Task answered) : StringReader(messages)
    {
        public override async ValueTask<int> ReadAsync(Memory<char> buffer, CancellationToken cancellationToken = default)
        {
            var count = await base.ReadAsync(buffer, cancellationToken);
            if (count != 0) return count;
            release.SetResult();
            await answered.WaitAsync(cancellationToken);
            return 0;
        }
    }
}
