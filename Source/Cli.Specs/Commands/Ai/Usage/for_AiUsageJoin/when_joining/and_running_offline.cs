// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.given;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.when_joining;

public class and_running_offline : a_session_scan
{
    void Establish() => _gitHub = null;

    Task Because() => Join(Session("root", 0.4m, [Issue], [PullRequest]));

    [Fact] void should_mark_rows_offline() => _result.Rows.Single().JoinStatus.ShouldEqual("offline");
    [Fact] void should_not_need_github() => (_result.Rows[0].Issue, _result.Rows[0].PullRequest, _result.Rows[0].CostShare).ShouldEqual((Issue, PullRequest, 0.4m));
}
