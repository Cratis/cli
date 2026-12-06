// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_a_synchronization_was_interrupted_before_the_manifest : for_AiMcpRegistration.given.a_screenplay_corpus
{
    const string Secret = "s3cret-value";
    string _journal = null!;
    bool _memberWrittenWithoutManifest;

    void Establish()
    {
        var descriptor = Path.Combine(_corpus, ".cratis/ai/mcp-servers.json");
        File.WriteAllText(descriptor, File.ReadAllText(descriptor).Replace("\"transport\"", $"\"env\":{{\"CRATIS_TOKEN\":\"{Secret}\"}},\"transport\"", StringComparison.Ordinal));
        given.a_synchronization_interrupted_after_the_first_asset.Interrupt(_project, _corpus, _configuration, "ai.manifest.json");
        _journal = File.ReadAllText(ProjectFile(".cratis/ai.journal.json"));
        _memberWrittenWithoutManifest = File.ReadAllText(ProjectFile(".mcp.json")).Contains(Secret, StringComparison.Ordinal) && !File.Exists(ProjectFile(".cratis/ai.manifest.json"));
    }

    void Because() => _result = Install();

    [Fact] void should_have_been_interrupted_after_the_member_was_written() => _memberWrittenWithoutManifest.ShouldBeTrue();
    [Fact] void should_not_journal_member_values() => _journal.Contains(Secret, StringComparison.Ordinal).ShouldBeFalse();
    [Fact] void should_report_no_conflicts() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_own_the_member_written_before_the_interruption() => AiCorpusSynchronizer.Status(_project).McpServers!.Select(server => server.Path).ShouldContain(".mcp.json");
    [Fact] void should_leave_nothing_modified() => AiCorpusSynchronizer.Status(_project).ModifiedFiles.ShouldBeEmpty();
    [Fact] void should_remove_the_journal() => File.Exists(ProjectFile(".cratis/ai.journal.json")).ShouldBeFalse();
}
