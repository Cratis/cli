// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiMcpRegistration.when_updating;

public class with_a_changed_original : given.a_screenplay_corpus
{
    const string Changed = """{"mcpServers":{"other":{"command":"edited-meanwhile"}}}""";
    Exception _error;

    void Establish() => Write(".mcp.json", """{"mcpServers":{"other":{"command":"user-tool"}}}""");

    void Because() => _error = Catch.Exception(() => AiCorpusSynchronizer.Synchronize(_project, _corpus, _configuration, new(false, AiFileOperations.Performing with
    {
        BeforeConfigurationOpen = path => File.WriteAllText(path, Changed)
    })));

    [Fact] void should_refuse_the_write() => _error.ShouldNotBeNull();
    [Fact] void should_leave_the_changed_file_intact() => File.ReadAllText(ProjectFile(".mcp.json")).ShouldEqual(Changed);
    [Fact] void should_leave_no_backup_behind() => Directory.GetFiles(_project, "*.bak").ShouldBeEmpty();
}
