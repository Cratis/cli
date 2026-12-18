// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.given;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.when_joining;

public class and_one_pull_request_is_missing : a_session_scan
{
    void Establish() => GivenMergedPullRequest(SecondPullRequest);

    Task Because() => Join(Session("root", 0.6m, [Issue], [PullRequest, SecondPullRequest]));

    [Fact] void should_report_the_missing_pull_request_and_continue() => _result.Rows.Select(row => row.JoinStatus).SequenceEqual(["pull-request-not-found", "joined"]).ShouldBeTrue();
    [Fact] void should_only_count_enriched_pull_requests_without_ci() => _result.Summary.PullRequestsWithoutCi.ShouldEqual(1);
}
