// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ValidateScreenplayCommand.when_selecting_a_scope;

public class and_plain_output_is_requested : given.a_scoped_cli_process
{
    void Establish() => _format = "plain";
    async Task Because() => await Run("--scope", "M.F.Clean");

    [Fact] void should_pass_for_the_scope() => _exitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_name_the_scope_in_the_scoped_summary() => _output.ShouldContain("In scope M.F.Clean: valid");
    [Fact] void should_count_only_the_scope() => _output.ShouldContain("0 error(s), 0 warning(s), 0 information");
    [Fact] void should_show_whole_application_counts() => _output.ShouldContain("whole application invalid: 2 error(s), 0 warning(s)");
}
