// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_UpdateInstallSource;

public class when_showing_native_linux_update_guidance : Specification
{
    string? _instructions;

    void Because() => _instructions = CliUpdate.GetManualUpdateInstructions(CliUpdateStrategy.ManualLinux);

    [Fact]
    void should_point_to_the_official_tool_without_a_download_or_privileged_recipe()
    {
        _instructions.ShouldNotBeNull();
        _instructions.ShouldContain("https://www.nuget.org/packages/Cratis.Cli");
        _instructions.ShouldNotContain("curl ");
        _instructions.ShouldNotContain(".tar.gz");
        _instructions.ShouldNotContain("sudo ");
    }
}
