// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.New;

namespace Cratis.Cli.for_NewExistingEntries;

public class when_checking_entries : Specification
{
    string _root = null!;

    void Establish()
    {
        _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "cratis-specs-newentries", Guid.NewGuid().ToString("N"))).FullName;
        Directory.CreateDirectory(Path.Combine(_root, ".cratis"));
        File.WriteAllText(Path.Combine(_root, ".cratis", "ai.json"), "{}");
        File.WriteAllText(Path.Combine(_root, ".cratis", "ai.manifest.json"), "{\"files\":[],\"integrations\":[{\"path\":\".claude/agents\"},{\"path\":\"AGENTS.md\"}],\"mcpServers\":[{\"path\":\".vscode/mcp.json\"}]}");
    }

    void Destroy() => Directory.Delete(_root, true);

    [Theory]
    [InlineData(".git", true)]
    [InlineData("README.md", true)]
    [InlineData(".cratis", true)]
    [InlineData(".claude", true)]
    [InlineData("AGENTS.md", true)]
    [InlineData(".vscode", true)]
    [InlineData("src", false)]
    [InlineData("settings.json", false)]
    public void should_admit_only_git_licensing_and_what_the_ai_install_wrote(string entry, bool admitted) => NewExistingEntries.Admits(_root, entry).ShouldEqual(admitted);
}
