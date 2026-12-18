// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.given;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.when_joining;

public class and_the_pull_request_was_merged : a_session_scan
{
    void Establish() => GivenMergedPullRequest(
        PullRequest,
        new AiGitHubWorkflowRun(
            10,
            "CI",
            "success",
            [
                new("build", "success", _created, _created.AddSeconds(10), _created.AddSeconds(40)),
                new("test", "success", _created, _created.AddSeconds(20), _created.AddSeconds(90))
            ]));

    Task Because() => Join(Session("root", 0.4m, [Issue], [PullRequest]));

    [Fact] async Task should_query_ci_by_the_head_sha() => await _gitHub.Received(1).WorkflowRuns(Repo, Head, Arg.Any<CancellationToken>());
    [Fact] async Task should_never_query_the_merge_sha() => await _gitHub.DidNotReceive().WorkflowRuns(Repo, Merge, Arg.Any<CancellationToken>());
    [Fact] void should_report_queue_and_run_seconds_separately() => (_result.Rows[0].CiQueueSeconds, _result.Rows[0].CiRunSeconds).ShouldEqual((30d, 100d));
    [Fact] void should_report_the_cost_of_merged_work() => (_result.Summary.MergedPullRequests, _result.Summary.CostPerMergedPullRequest).ShouldEqual((1, new AiUsageJoinCostPerPullRequest(0.4m, 0.4m)));
}
