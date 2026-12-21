// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.given;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.when_joining;

public class and_ci_timestamps_are_incomplete : a_session_scan
{
    void Establish() => GivenMergedPullRequest(
        PullRequest,
        new AiGitHubWorkflowRun(
            10,
            "CI",
            null,
            [
                new("build", null, _created, _created.AddSeconds(20), null),
                new("test", "success", _created, _created.AddSeconds(10), _created.AddSeconds(50))
            ]));

    Task Because() => Join(Session("root", 0.4m, [Issue], [PullRequest]));

    [Fact] void should_report_unavailable_rather_than_zero() => _result.Rows[0].CiRunSeconds.ShouldBeNull();
    [Fact] void should_still_report_complete_queue_time() => _result.Rows[0].CiQueueSeconds.ShouldEqual(30d);
}
