// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageReport;

public class when_costs_overflow : Specification
{
    static readonly string[] _entries =
    [
        """{"type":"message","message":{"role":"assistant","model":"large-model","usage":{"cost":{"total":79228162514264337593543950335}}}}""",
        """{"type":"message","message":{"role":"assistant","model":"large-model","usage":{"cost":{"total":1}}}}""",
        """{"type":"message","message":{"role":"assistant","model":"small-model","usage":{"cost":{"total":3}}}}""",
        """{"type":"compaction","usage":{"cost":{"total":79228162514264337593543950335}}}""",
        """{"type":"branch_summary","usage":{"cost":{"total":1}}}""",
        """{"type":"message","message":{"role":"toolResult","usage":{"cost":{"total":79228162514264337593543950335}}}}""",
        """{"type":"message","message":{"role":"toolResult","usage":{"cost":{"total":1}}}}"""
    ];

    AiSessionScan _scan;
    AiUsageReport _report;

    void Establish()
    {
        var reader = new PiSessionLogReader();
        var redaction = new AiUsageRedaction("/home/spec-user", []);
        var first = reader.Read("first.jsonl", """{"type":"session","id":"56bcd13f-f015-4ae0-b9f6-6df1c7466bf6","cwd":"/home/spec-user/example"}""", _entries, redaction, 5);
        var second = reader.Read("second.jsonl", """{"type":"session","id":"c1cab379-92d7-4d20-b3a5-5d2d4d729a0d","cwd":"/home/spec-user/example"}""", _entries, redaction, 5);
        _scan = new([first, second], 2, 0, 0, 0, first.MalformedLines + second.MalformedLines);
    }

    void Because() => _report = AiUsageReport.From(_scan, includeSessions: true);

    [Fact] void should_saturate_session_cost() => _report.Sessions![0].OwnCost.ShouldEqual(decimal.MaxValue);
    [Fact] void should_saturate_total_own_cost() => _report.Totals.OwnCost.ShouldEqual(decimal.MaxValue);
    [Fact] void should_saturate_nested_tool_cost() => _report.Totals.NestedToolCost.ShouldEqual(decimal.MaxValue);
    [Fact] void should_saturate_lane_cost() => _report.ByLane.Single().Cost.ShouldEqual(decimal.MaxValue);
    [Fact] void should_saturate_model_cost() => _report.ByModel.Single(model => model.Model == "large-model").Cost.ShouldEqual(decimal.MaxValue);
    [Fact] void should_saturate_summary_cost() => _report.ByModel.Single(model => model.Model == "(summary)").Cost.ShouldEqual(decimal.MaxValue);
    [Fact] void should_preserve_costs_that_do_not_overflow() => _report.ByModel.Single(model => model.Model == "small-model").Cost.ShouldEqual(6m);
    [Fact] void should_not_count_saturated_costs_as_malformed() => _report.Files.MalformedLines.ShouldEqual(0);
}
