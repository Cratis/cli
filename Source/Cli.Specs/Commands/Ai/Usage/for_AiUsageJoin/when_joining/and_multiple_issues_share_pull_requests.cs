// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.given;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.when_joining;

public class and_multiple_issues_share_pull_requests : a_session_scan
{
    void Establish()
    {
        GivenMergedPullRequest(PullRequest);
        GivenMergedPullRequest(SecondPullRequest);
    }

    Task Because() => Join(Session("root", 1m, [Issue, Repo + "#2", Repo + "#3"], [SecondPullRequest, PullRequest]));

    [Fact] void should_not_multiply_attributed_cost_by_the_number_of_issues() => _result.Rows.Sum(row => row.CostShare).ShouldEqual(1m);
    [Fact] async Task should_only_look_up_a_pull_request_once() => await _gitHub.Received(1).PullRequest(AiPullRequestReference.Parse(PullRequest), Arg.Any<CancellationToken>());
}
