// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_SpecsCommand.when_running_specifications;

public class and_reference_execution_is_unsupported : given.a_model_with_specifications
{
    CommandOutcome _json;
    CommandOutcome _text;

    void Establish()
    {
        // A reducer whose transitions live in an attached C# file is opaque to the reference evaluator, which never
        // executes attached code: it reports the capability it lacks instead.
        Write("Fold.cs", "return new ProjectSummary(context.Event.Code);");
        Rewrite(
            string.Join('\n', "      projection ProjectSummaryProjection => ProjectSummary", "        from ProjectRegistered key code", "          code = code"),
            string.Join('\n', "      reducer Fold => ProjectSummary", "        on ProjectRegistered", "          file Fold.cs"));
    }

    async Task Because()
    {
        _json = await Run("specs", "--format", "json");
        _text = await Run("specs");
    }

    [Fact] void should_report_nothing_conclusive() => _json.ExitCode.ShouldEqual(3);
    [Fact] void should_report_the_outcome_as_unsupported() => _json.Report.GetProperty("outcome").GetString().ShouldEqual("unsupported");
    [Fact] void should_still_select_every_specification() => _json.Report.GetProperty("selected").GetInt32().ShouldEqual(3);
    [Fact] void should_count_the_unsupported_specification() => _json.Report.GetProperty("unsupported").GetInt32().ShouldEqual(1);
    [Fact] void should_never_count_an_unsupported_specification_as_failed() => _json.Report.GetProperty("failed").GetInt32().ShouldEqual(0);
    [Fact] void should_leave_an_unsupported_specification_out_of_the_executed_count() => _json.Report.GetProperty("executed").GetInt32().ShouldEqual(2);
    [Fact] void should_count_the_specifications_it_could_run() => _json.Report.GetProperty("passed").GetInt32().ShouldEqual(2);

    [Fact]
    void should_report_the_unsupported_specification_as_unsupported() =>
        Row(_json.Report, QuerySpecification).GetProperty("outcome").GetString().ShouldEqual("unsupported");

    [Fact]
    void should_report_its_execution_as_unsupported() =>
        Row(_json.Report, QuerySpecification).GetProperty("executionOutcome").GetString().ShouldEqual("Unsupported");

    [Fact]
    void should_name_the_capability_it_lacks() =>
        Row(_json.Report, QuerySpecification).GetProperty("capability").GetString().ShouldEqual("Projection");

    [Fact]
    void should_say_why_that_capability_is_needed() =>
        Row(_json.Report, QuerySpecification).GetProperty("reason").GetString().ShouldContain("Fold");

    [Fact]
    void should_report_failures_without_calling_the_specification_failed() =>
        Row(_json.Report, QuerySpecification).GetProperty("failures").GetArrayLength().ShouldBeGreaterThan(0);

    [Fact]
    void should_name_the_unsupported_specification_with_its_outcome_in_text() =>
        _text.Lines.ShouldContain($"unsupported: {QuerySpecification}");

    [Fact]
    void should_show_the_capability_and_its_reason_in_text() =>
        _text.Lines.ShouldContain(line => line.StartsWith("  Projection: ", StringComparison.Ordinal));

    [Fact]
    void should_count_the_run_on_the_last_line_in_text() =>
        _text.Lines[^1].ShouldEqual("unsupported: 3 discovered, 3 selected, 2 executed; 2 passed, 0 failed, 1 unsupported");
}
