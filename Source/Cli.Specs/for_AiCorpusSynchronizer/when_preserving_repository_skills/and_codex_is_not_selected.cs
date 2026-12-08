// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_preserving_repository_skills;

public class and_codex_is_not_selected : given.a_project_with_repository_skills
{
    void Establish() => WriteRepositorySkill(".agents/skills", "local", OwnSkill);

    void Because() => _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, AllHarnesses with { Harnesses = ["claude", "pi"] });

    [Fact] void should_not_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_not_add_entries_to_the_unselected_folder() => Directory.GetFileSystemEntries(Absolute(".agents/skills")).Length.ShouldEqual(1);
    [Fact] void should_link_claude_to_the_corpus() => LinkTarget(".claude/skills").ShouldEqual("../.cratis/ai/skills");
    [Fact] void should_link_pi_to_the_corpus() => LinkTarget(".pi/skills").ShouldEqual("../.cratis/ai/skills");
}
