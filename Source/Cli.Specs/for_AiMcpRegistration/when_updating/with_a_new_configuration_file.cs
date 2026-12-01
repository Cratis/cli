// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable CA1416 // The mode is read only after the Windows early return.

namespace Cratis.Cli.for_AiMcpRegistration.when_updating;

public class with_a_new_configuration_file : given.a_screenplay_corpus
{
    void Because() => _result = Install();

    [Fact] void should_create_the_file() => Read(".mcp.json")["mcpServers"]["screenplay"].ShouldNotBeNull();
    [Fact] void should_leave_no_backup_behind() => Directory.GetFiles(_project, "*.bak", SearchOption.AllDirectories).ShouldBeEmpty();
    [Fact] void should_use_the_default_creation_mode() => ShouldMatchDefaultMode(ProjectFile(".mcp.json"));

    void ShouldMatchDefaultMode(string path)
    {
        if (OperatingSystem.IsWindows()) return;
        var probe = ProjectFile("mode-probe");
        File.WriteAllText(probe, string.Empty);
        File.GetUnixFileMode(path).ShouldEqual(File.GetUnixFileMode(probe));
    }
}
