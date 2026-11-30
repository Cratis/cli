// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_UpdateInstallSource;

public class when_the_installed_executable_is_missing : Specification
{
    DirectoryInfo _install = null!;
    bool _shown;

    void Establish() => _install = Directory.CreateTempSubdirectory("cratis-install-");

    async Task Because() => _shown = await CliUpdate.RunReleaseNotes(
        CliUpdateStrategy.DotNetTool,
        _install.FullName,
        "3.166.0",
        "3.165.3",
        OutputFormats.Plain,
        true,
        _ => throw new InvalidOperationException("Unexpected process launch"));

    [Fact] void should_not_launch_a_fallback_command() => _shown.ShouldBeFalse();

    void Destroy() => _install.Delete(recursive: true);
}
