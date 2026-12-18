// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.given;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.when_joining;

public class and_a_child_session_has_no_attribution : a_session_scan
{
    Task Because() => Join(Session("child", 0.2m, [], [], "root"), Session("root", 0.3m, [Issue], [PullRequest], nestedCost: 0.2m));

    [Fact] void should_inherit_its_parents_attribution() => _result.Rows.Single().SessionIds.SequenceEqual(["child", "root"]).ShouldBeTrue();
    [Fact] void should_count_its_cost_once() => (_result.Rows[0].CostShare, _result.Summary.TotalCost).ShouldEqual((0.5m, 0.5m));
}
