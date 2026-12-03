// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_SpecsCommand.when_running_specifications;

public class and_the_model_does_not_bind : given.a_model_with_specifications
{
    CommandOutcome _json;
    CommandOutcome _text;

    void Establish() => Rewrite("from ProjectRegistered key code", "from ProjectMissing key code");

    async Task Because()
    {
        _json = await Run("specs", "--format", "json");
        _text = await Run("specs");
    }

    [Fact] void should_report_nothing_conclusive() => _json.ExitCode.ShouldEqual(3);
    [Fact] void should_report_the_outcome_as_unbound() => _json.Report.GetProperty("outcome").GetString().ShouldEqual("unbound");
    [Fact] void should_still_report_what_the_model_declares() => _json.Report.GetProperty("discovered").GetInt32().ShouldEqual(3);
    [Fact] void should_select_nothing() => _json.Report.GetProperty("selected").GetInt32().ShouldEqual(0);
    [Fact] void should_execute_nothing() => _json.Report.GetProperty("executed").GetInt32().ShouldEqual(0);
    [Fact] void should_report_no_rows() => _json.Report.GetProperty("results").GetArrayLength().ShouldEqual(0);
    [Fact] void should_report_the_errors_that_stopped_it_binding() => Errors().ShouldNotBeEmpty();
    [Fact] void should_code_each_error() => Errors()[0].GetProperty("code").GetString()!.StartsWith("PLAY", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_locate_each_error() => Errors()[0].GetProperty("location").GetProperty("path").GetString().ShouldEqual("application.play");

    [Fact]
    void should_locate_each_error_in_text() => _text.Lines.ShouldContain(line =>
        line.StartsWith("application.play(", StringComparison.Ordinal) && line.Contains("): Error PLAY", StringComparison.Ordinal));

    [Fact]
    void should_count_the_run_on_the_last_line_in_text() =>
        _text.Lines[^1].ShouldEqual("unbound: 3 discovered, 0 selected, 0 executed; 0 passed, 0 failed, 0 unsupported");

    JsonElement[] Errors() =>
        [.. _json.Report.GetProperty("diagnostics").EnumerateArray().Where(diagnostic => diagnostic.GetProperty("severity").GetString() == "Error")];
}
