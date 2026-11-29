// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiInstallCommand.when_writing;

public class and_codescene_is_selected : given.captured_install_output
{
    void Because() => Write(OutputFormats.Json, ["cratis/codescene"]);

    [Fact] void should_include_the_setup_command_in_warnings() => Warnings().Any(warning => warning.Contains("brew install cs-mcp", StringComparison.Ordinal)).ShouldBeTrue();
    [Fact] void should_preserve_existing_warnings() => Warnings().ShouldContain("Existing warning");
    [Fact] void should_not_modify_the_result() => _result.Warnings.ShouldContainOnly("Existing warning");
    [Fact] void should_succeed() => _exitCode.ShouldEqual(ExitCodes.Success);
}
