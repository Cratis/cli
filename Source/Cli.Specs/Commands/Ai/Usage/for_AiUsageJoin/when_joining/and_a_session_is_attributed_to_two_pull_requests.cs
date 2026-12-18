// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.given;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.when_joining;

public class and_a_session_is_attributed_to_two_pull_requests : a_session_scan
{
    Task Because() => Join(Session("root", 0.3m, [Issue], [SecondPullRequest, PullRequest]));

    [Fact] void should_split_its_cost_between_them() => _result.Rows.Select(row => (row.PullRequest, row.CostShare)).SequenceEqual([(PullRequest, 0.15m), (SecondPullRequest, 0.15m)]).ShouldBeTrue();
    [Fact] void should_keep_the_total_equal_to_own_cost() => (_result.Rows.Sum(row => row.CostShare), _result.Summary.TotalCost).ShouldEqual((0.3m, 0.3m));
}
