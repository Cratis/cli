// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.given;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.when_joining;

public class and_an_issue_has_no_pull_request : a_session_scan
{
    Task Because() => Join(Session("root", 0.5m, [Issue], []));

    [Fact] void should_report_a_no_pull_request_row() => (_result.Rows.Single().Issue, _result.Rows[0].JoinStatus).ShouldEqual((Issue, "no-pull-request"));
}
