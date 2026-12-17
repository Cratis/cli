// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageReport;

public class when_aggregating : Specification
{
    const string RootId = "afb404b5-ec09-4e76-bd13-d1e90bc7e100";
    const string ChildId = "81108037-3858-456e-8ff5-072307af2486";
    AiSessionScan _scan;
    AiUsageReport _report;

    void Establish()
    {
        var root = new AiSessionRecord(RootId, null, "pi", "l235", "~/example-one", null, null, new Dictionary<string, decimal> { ["model-a"] = 0.2m }, 0.3m, [], [], 3, 2, 3, [], [], 0);
        var child = new AiSessionRecord(ChildId, RootId, "pi", "l236", "~/example-two", null, null, new Dictionary<string, decimal> { ["model-b"] = 0.3m }, 0m, [], [], 5, 0, 0, [], [], 0);
        _scan = new([root, child], 2, 0, 0, 0, 0);
    }

    void Because() => _report = AiUsageReport.From(_scan, includeSessions: false);

    [Fact] void should_count_each_sessions_own_cost_once() => _report.Totals.OwnCost.ShouldEqual(0.5m);
    [Fact] void should_report_nested_cost_separately() => _report.Totals.NestedToolCost.ShouldEqual(0.3m);
    [Fact] void should_group_cost_by_lane() => _report.ByLane.Select(lane => (lane.Lane, lane.Cost)).ShouldContainOnly(("l235", 0.2m), ("l236", 0.3m));
    [Fact] void should_group_cost_by_model() => _report.ByModel.Select(model => (model.Model, model.Cost)).ShouldContainOnly(("model-a", 0.2m), ("model-b", 0.3m));
    [Fact] void should_count_human_interventions_in_root_sessions_only() => (_report.HumanInterventions.Messages, _report.HumanInterventions.Sessions).ShouldEqual((2, 1));
    [Fact] void should_report_handoffs_per_compaction() => _report.Handoffs.CallsPerCompaction.ShouldEqual(1.5m);
    [Fact] void should_leave_out_the_session_index_by_default() => _report.Sessions.ShouldBeNull();
}
