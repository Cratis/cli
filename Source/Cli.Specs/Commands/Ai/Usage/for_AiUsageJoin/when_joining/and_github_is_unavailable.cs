// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.given;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.when_joining;

public class and_github_is_unavailable : a_session_scan
{
    void Establish() => _gitHub.PullRequest(AiPullRequestReference.Parse(PullRequest), Arg.Any<CancellationToken>())
        .Returns(Task.FromException<AiGitHubPullRequest?>(new AiGitHubUnavailable("GitHub unavailable.")));

    Task Because() => Join(Session("root", 0.4m, [Issue], [PullRequest, SecondPullRequest]));

    [Fact] void should_keep_the_local_rows() => _result.Rows.Select(row => row.PullRequest).SequenceEqual([PullRequest, SecondPullRequest]).ShouldBeTrue();
    [Fact] void should_mark_rows_not_joined() => _result.Summary.RowsNotJoined["github-unavailable"].ShouldEqual(2);
    [Fact] async Task should_stop_calling_github() => await _gitHub.DidNotReceive().PullRequest(AiPullRequestReference.Parse(SecondPullRequest), Arg.Any<CancellationToken>());
    [Fact] void should_report_a_diagnostic() => _result.Diagnostics.Count.ShouldEqual(1);
}
