// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_SpecsCommand.when_running_specifications;

public class and_a_specification_fails : given.a_model_with_specifications
{
    CommandOutcome _json;
    CommandOutcome _text;

    void Establish() => Rewrite(
        string.Join('\n', "        when query ProjectByCode", "          code = \"abc\"", "        then result", "          code = \"abc\""),
        string.Join('\n', "        when query ProjectByCode", "          code = \"zzz\"", "        then result", "          code = \"zzz\""));

    async Task Because()
    {
        _json = await Run("specs", "--format", "json");
        _text = await Run("specs");
    }

    [Fact] void should_fail_the_run() => _json.ExitCode.ShouldEqual(1);
    [Fact] void should_report_the_outcome_as_failed() => _json.Report.GetProperty("outcome").GetString().ShouldEqual("failed");
    [Fact] void should_still_execute_every_selected_specification() => _json.Report.GetProperty("executed").GetInt32().ShouldEqual(3);
    [Fact] void should_count_the_specifications_that_held() => _json.Report.GetProperty("passed").GetInt32().ShouldEqual(2);
    [Fact] void should_count_the_specification_that_did_not() => _json.Report.GetProperty("failed").GetInt32().ShouldEqual(1);
    [Fact] void should_count_nothing_as_unsupported() => _json.Report.GetProperty("unsupported").GetInt32().ShouldEqual(0);

    [Fact]
    void should_report_the_failing_specification_as_failed() =>
        Row(_json.Report, QuerySpecification).GetProperty("outcome").GetString().ShouldEqual("failed");

    [Fact]
    void should_report_what_did_not_hold() =>
        Row(_json.Report, QuerySpecification).GetProperty("failures").GetArrayLength().ShouldBeGreaterThan(0);

    [Fact]
    void should_leave_the_specifications_that_held_without_failures() =>
        Row(_json.Report, CommandSpecification).GetProperty("failures").GetArrayLength().ShouldEqual(0);

    [Theory]
    [InlineData("plain")]
    [InlineData("table")]
    public async Task should_use_one_result_line_only_in_plain_output(string format)
    {
        var outcome = await Run("specs", "-o", format);
        var firstFailure = Row(_json.Report, QuerySpecification).GetProperty("failures")[0].GetString()!.Split('\n')[0];

        outcome.ExitCode.ShouldEqual(_text.ExitCode);
        if (format == "plain")
        {
            outcome.Lines.ShouldContain($"PASS {CommandSpecification}");
            outcome.Lines.ShouldContain($"FAIL {QuerySpecification}: {firstFailure}");
            outcome.Lines.Any(line => line.StartsWith("  ", StringComparison.Ordinal)).ShouldBeFalse();
        }
        else
        {
            outcome.Lines.ShouldEqual(_text.Lines);
            outcome.Lines.ShouldContain($"  {firstFailure}");
        }
    }

    [Fact]
    void should_count_the_run_on_the_last_line_in_text() =>
        _text.Lines[^1].ShouldEqual("failed: 3 discovered, 3 selected, 3 executed; 2 passed, 1 failed, 0 unsupported");

    [Fact] void should_fail_the_run_in_text() => _text.ExitCode.ShouldEqual(1);
}
