// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_UpdateInstallSource;

public class when_showing_windows_package_update_guidance : Specification
{
    [Theory]
    [InlineData(CliUpdateStrategy.Winget, null, "winget upgrade --id Cratis.Cli --exact --source winget")]
    [InlineData(CliUpdateStrategy.Winget, "1.2.3", "winget upgrade --id Cratis.Cli --exact --source winget --version 1.2.3")]
    [InlineData(CliUpdateStrategy.Chocolatey, null, "choco upgrade cratis -y")]
    [InlineData(CliUpdateStrategy.Chocolatey, "1.2.3", "choco upgrade cratis -y --version 1.2.3")]
    [InlineData(CliUpdateStrategy.Chocolatey, "1.2", "choco upgrade cratis -y --version 1.2.0")]
    void should_print_the_exact_upgrade_command(CliUpdateStrategy strategy, string? version, string command)
    {
        var guidance = CliUpdate.GetManualUpdateInstructions(strategy, version);

        guidance.ShouldNotBeNull();
        guidance.EndsWith($": {command}", StringComparison.Ordinal).ShouldBeTrue();
    }

    [Theory]
    [InlineData(CliUpdateStrategy.Winget, "winget upgrade")]
    [InlineData(CliUpdateStrategy.Chocolatey, "choco upgrade")]
    void should_name_the_package_manager_command_in_the_hint(CliUpdateStrategy strategy, string command)
    {
        var hint = CliUpdate.GetUpdateHint(strategy, "1.0.0", "1.1.0");

        hint.ShouldContain("1.0.0 -> 1.1.0");
        hint.ShouldContain(command);
    }
}
