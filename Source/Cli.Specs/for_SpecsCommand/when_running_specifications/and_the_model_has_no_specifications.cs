// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_SpecsCommand.when_running_specifications;

public class and_the_model_has_no_specifications : given.a_model_with_specifications
{
    CommandOutcome _json;
    CommandOutcome _text;

    void Establish() => _modelFile = Write("application.play", string.Join(
        '\n',
        "concept ProjectCode : String",
        "module Projects",
        "  feature Registration",
        "    slice StateChange Register",
        "      command RegisterProject",
        "        code ProjectCode identifier",
        "        produces ProjectRegistered",
        "          for code",
        "          code = code",
        "      event ProjectRegistered",
        "        code ProjectCode"));

    async Task Because()
    {
        _json = await Run("specs", "--format", "json");
        _text = await Run("specs");
    }

    [Fact] void should_not_pass_a_run_that_checked_nothing() => _json.ExitCode.ShouldEqual(3);
    [Fact] void should_report_the_outcome_as_none() => _json.Report.GetProperty("outcome").GetString().ShouldEqual("none");
    [Fact] void should_discover_nothing() => _json.Report.GetProperty("discovered").GetInt32().ShouldEqual(0);
    [Fact] void should_select_nothing() => _json.Report.GetProperty("selected").GetInt32().ShouldEqual(0);
    [Fact] void should_report_no_rows() => _json.Report.GetProperty("results").GetArrayLength().ShouldEqual(0);

    [Fact]
    void should_say_so_on_the_last_line_in_text() =>
        _text.Lines[^1].ShouldEqual("none: 0 discovered, 0 selected, 0 executed; 0 passed, 0 failed, 0 unsupported");
}
