// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_SpecsCommand;

public class when_choosing_the_report_format : given.a_model_with_specifications
{
    const string Counts = "passed: 3 discovered, 3 selected, 3 executed; 3 passed, 0 failed, 0 unsupported\n";

    CommandOutcome _plain;
    CommandOutcome _table;
    CommandOutcome _indented;
    CommandOutcome _compact;

    async Task Because()
    {
        _plain = await Run("specs", "-o", "plain");
        _table = await Run("specs", "-o", "table");
        _indented = await Run("specs", "-o", "json");
        _compact = await Run("specs", "-o", "json-compact");
    }

    [Fact] void should_select_text_for_plain() => _plain.Text.EndsWith(Counts, StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_select_text_for_table() => _table.Text.EndsWith(Counts, StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_indent_json_for_the_generic_output_format() => _indented.Text.ShouldContain("\n  \"outcome\": \"passed\"");
    [Fact] void should_write_one_line_for_compact_json() => _compact.Text.TrimEnd('\n').ShouldNotContain("\n");
    [Fact] void should_report_the_same_outcome_whichever_format_is_chosen() =>
        _indented.Report.GetProperty("outcome").GetString().ShouldEqual(_compact.Report.GetProperty("outcome").GetString());

    [Fact] void should_pass_for_plain() => _plain.ExitCode.ShouldEqual(0);
    [Fact] void should_pass_for_table() => _table.ExitCode.ShouldEqual(0);
    [Fact] void should_pass_for_indented_json() => _indented.ExitCode.ShouldEqual(0);
    [Fact] void should_pass_for_compact_json() => _compact.ExitCode.ShouldEqual(0);
}
