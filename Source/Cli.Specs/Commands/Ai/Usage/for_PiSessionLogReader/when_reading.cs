// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai.Usage.for_PiSessionLogReader;

public class when_reading : Specification
{
    const string Session = "e863c96d-62a0-4f3e-8138-b14e5d7d396c";
    const string Parent = "8cf5589a-5498-43a1-ac49-9c772f6a48fb";
    PiSessionLogReader _reader;
    AiSessionRecord _record;

    void Establish() => _reader = new();

    void Because() => _record = _reader.Read(
        "session.jsonl",
        $$$$$"""{"type":"session","version":4,"id":"{{{{{Session}}}}}","timestamp":"2026-10-01T10:00:00Z","cwd":"/home/spec-user/repos/.worktrees/l235-x","parentSession":"/private/directory/2026-10-01T09-00-00_{{{{{Parent}}}}}.jsonl.gz"}""",
        [
            """{"type":"message","message":{"role":"user","content":"synthetic start"}}""",
            """{"type":"message","message":{"role":"user","content":"synthetic follow-up"}}""",
            """{"type":"message","message":{"role":"assistant","model":"fixture-model-a","usage":{"cost":{"total":0.12345}},"content":[{"type":"toolCall","id":"call-1","name":"context_handoff","arguments":{"goal":"<!-- agent-trace:v1 session=synthetic issue=Cratis/AI#860 -->"}}]}}""",
            "{not JSON",
            """{"type":"compaction","timestamp":"2026-10-01T10:05:00Z","usage":{"cost":{"total":0.01}}}""",
            """{"type":"branch_summary","usage":{"cost":{"total":0.02}}}""",
            """{"type":"message","message":{"role":"user","content":"synthetic continuation"}}""",
            """{"type":"message","message":{"role":"assistant","model":"fixture-model-b","usage":{"cost":{"total":0.25}},"content":[{"type":"toolCall","id":"call-2","name":"bash","arguments":{"command":"gh pr create"}}]}}""",
            """{"type":"message","timestamp":"2026-10-01T10:04:00Z","message":{"role":"toolResult","toolCallId":"call-2","toolName":"bash","isError":true,"usage":{"cost":{"total":1.25}},"content":[{"type":"text","text":"https://github.com/Cratis/Cli/pull/123"}]}}""",
            """{"type":"future_entry","timestamp":"2026-10-01T10:03:00Z"}""",
            """{"type":"message","message":{"role":"assistant","model":"fixture-model-b","usage":{"cost":{"total":"not a number"}}}}""",
            " "
        ],
        new("/home/spec-user", []),
        5);

    [Fact] void should_read_the_session_id() => _record.Id.ShouldEqual(Session);
    [Fact] void should_take_the_parent_id_from_the_parent_file_name() => _record.ParentId.ShouldEqual(Parent);
    [Fact] void should_sum_cost_per_model() => _record.CostByModel.OrderBy(pair => pair.Key, StringComparer.Ordinal).ShouldContainOnly(
        KeyValuePair.Create("(summary)", 0.03m), KeyValuePair.Create("fixture-model-a", 0.12345m), KeyValuePair.Create("fixture-model-b", 0.25m));
    [Fact] void should_keep_tool_reported_cost_out_of_own_cost() => (_record.OwnCost, _record.NestedToolCost).ShouldEqual((0.40345m, 1.25m));
    [Fact] void should_count_malformed_lines() => _record.MalformedLines.ShouldEqual(1);
    [Fact] void should_count_compactions_and_handoff_calls() => (_record.Compactions, _record.HandoffCalls).ShouldEqual((1, 1));
    [Fact] void should_count_errors_per_tool() => _record.Tools.Single(tool => tool.Tool == "bash").ShouldEqual(new AiToolUse("bash", 1, 1));
    [Fact] void should_count_user_messages() => _record.UserMessages.ShouldEqual(3);
    [Fact] void should_read_the_issue_from_the_trace_marker() => _record.Issues.ShouldContainOnly("Cratis/AI#860");
    [Fact] void should_read_the_created_pull_request() => _record.PullRequests.ShouldContainOnly("Cratis/Cli#123");
    [Fact] void should_shorten_the_home_directory_in_the_cwd() => _record.Cwd.ShouldEqual("~/repos/.worktrees/l235-x");
    [Fact] void should_use_the_latest_timestamp() => _record.Ended.ShouldEqual(new DateTimeOffset(2026, 10, 1, 10, 5, 0, TimeSpan.Zero));
}
