// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_SpecsCommand.when_running_specifications;

public class and_every_specification_passes : given.a_model_with_specifications
{
    CommandOutcome _json;
    CommandOutcome _text;

    async Task Because()
    {
        _json = await Run("specs", "--format", "json");
        _text = await Run("specs");
    }

    [Fact] void should_pass_the_run() => _json.ExitCode.ShouldEqual(0);
    [Fact] void should_report_the_outcome_as_passed() => _json.Report.GetProperty("outcome").GetString().ShouldEqual("passed");
    [Fact] void should_discover_every_specification() => _json.Report.GetProperty("discovered").GetInt32().ShouldEqual(3);
    [Fact] void should_select_every_specification() => _json.Report.GetProperty("selected").GetInt32().ShouldEqual(3);
    [Fact] void should_execute_every_selected_specification() => _json.Report.GetProperty("executed").GetInt32().ShouldEqual(3);
    [Fact] void should_count_every_specification_as_passed() => _json.Report.GetProperty("passed").GetInt32().ShouldEqual(3);
    [Fact] void should_count_nothing_as_failed() => _json.Report.GetProperty("failed").GetInt32().ShouldEqual(0);
    [Fact] void should_count_nothing_as_unsupported() => _json.Report.GetProperty("unsupported").GetInt32().ShouldEqual(0);
    [Fact] void should_report_a_row_per_specification() => Outcomes(_json.Report).ShouldContainOnly(["passed", "passed", "passed"]);

    [Fact]
    void should_report_the_fields_the_standalone_tool_reports_in_its_own_order() =>
        _json.Report.EnumerateObject().Select(field => field.Name).ToArray().SequenceEqual(
            ["sourceRevision", "outcome", "discovered", "selected", "executed", "passed", "failed", "unsupported", "diagnostics", "planIssues", "results"]).ShouldBeTrue();

    [Fact]
    void should_report_the_revision_of_the_source_it_read() =>
        _json.Report.GetProperty("sourceRevision").GetString()!.StartsWith("source:", StringComparison.Ordinal).ShouldBeTrue();

    [Fact]
    void should_report_an_accepted_execution_for_a_command_that_is_expected_to_succeed() =>
        Row(_json.Report, CommandSpecification).GetProperty("executionOutcome").GetString().ShouldEqual("Accepted");

    [Fact]
    void should_report_a_rejected_execution_for_a_command_that_is_expected_to_be_refused() =>
        Row(_json.Report, RejectionSpecification).GetProperty("executionOutcome").GetString().ShouldEqual("Rejected");

    [Fact]
    void should_report_the_semantic_id_of_each_specification() =>
        Row(_json.Report, QuerySpecification).GetProperty("semanticId").GetString()!.StartsWith("sem1:", StringComparison.Ordinal).ShouldBeTrue();

    [Fact]
    void should_leave_the_capability_unset_for_a_specification_it_could_run() =>
        Row(_json.Report, QuerySpecification).GetProperty("capability").ValueKind.ShouldEqual(JsonValueKind.Null);

    [Fact] void should_write_one_compact_line_for_format_json() => _json.Text.TrimEnd('\n').ShouldNotContain("\n");

    [Fact] void should_pass_the_run_in_text() => _text.ExitCode.ShouldEqual(0);
    [Fact] void should_name_each_specification_with_its_outcome_in_text() => _text.Lines.ShouldContain($"passed: {CommandSpecification}");

    [Fact]
    void should_count_the_run_on_the_last_line_in_text() =>
        _text.Lines[^1].ShouldEqual("passed: 3 discovered, 3 selected, 3 executed; 3 passed, 0 failed, 0 unsupported");

    [Fact]
    void should_locate_each_diagnostic_in_text() => _text.Lines.ShouldContain(line =>
        line.StartsWith("application.play(", StringComparison.Ordinal) && line.Contains(": Information PLAY", StringComparison.Ordinal));
}
