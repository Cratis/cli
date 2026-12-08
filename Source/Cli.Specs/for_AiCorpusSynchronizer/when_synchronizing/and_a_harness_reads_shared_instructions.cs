// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_a_harness_reads_shared_instructions : given.a_corpus_for_all_harnesses
{
    const string GeneralRules = ".cratis/ai/rules/general.md";

    void Establish()
    {
        var cursorRules = Path.Combine(_corpus, ".cratis", "ai", "harnesses", "cursor", "rules");
        Directory.CreateDirectory(cursorRules);
        File.WriteAllText(Path.Combine(cursorRules, "cratis.mdc"), $"---\nalwaysApply: true\n---\n@{GeneralRules}");
    }

    [Theory]
    [InlineData("claude", "CLAUDE.md", false)]
    [InlineData("claude", "CLAUDE.md", true)]
    [InlineData("claude", ".claude/CLAUDE.md", false)]
    [InlineData("claude", ".claude/CLAUDE.md", true)]
    [InlineData("codex", "AGENTS.md", false)]
    [InlineData("codex", "AGENTS.md", true)]
    [InlineData("opencode", "AGENTS.md", false)]
    [InlineData("opencode", "AGENTS.md", true)]
    [InlineData("pi", "AGENTS.md", false)]
    [InlineData("pi", "AGENTS.md", true)]
    [InlineData("copilot", ".github/copilot-instructions.md", false)]
    [InlineData("copilot", ".github/copilot-instructions.md", true)]
    [InlineData("cursor", ".cursor/rules/cratis.mdc", false)]
    [InlineData("cursor", ".cursor/rules/cratis.mdc", true)]
    void should_make_general_rules_reachable_from_the_harness_instructions(string harness, string entryPoint, bool hasProjectInstructions)
    {
        if (hasProjectInstructions)
        {
            Directory.CreateDirectory(Path.Combine(_project, ".cratis"));
            File.WriteAllText(Path.Combine(_project, ".cratis", "PROJECT.md"), "# Project\n\n## Conventions\n\nLocal guidance\n");
        }

        var configuration = AllHarnesses with { Harnesses = [harness] };
        AiCorpusSynchronizer.Synchronize(_project, _corpus, configuration).Conflicts.ShouldBeEmpty();

        var instructions = File.ReadAllText(Path.Combine(_project, entryPoint));
        var sharedRules = File.ReadAllText(Path.Combine(_project, GeneralRules));
        (instructions == sharedRules || instructions.Contains(GeneralRules, StringComparison.Ordinal)).ShouldBeTrue();
    }
}
