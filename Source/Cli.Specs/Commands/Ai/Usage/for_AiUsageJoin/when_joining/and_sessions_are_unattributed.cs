// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.given;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.when_joining;

public class and_sessions_are_unattributed : a_session_scan
{
    Task Because() => Join(Session("unattributed", 0.25m, [], []), Session("attributed", 0.5m, [Issue], []));

    [Fact] void should_count_unattributed_sessions_and_cost() => (_result.Summary.UnattributedSessions, _result.Summary.UnattributedCost).ShouldEqual((1, 0.25m));
}
