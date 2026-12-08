// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_preserving_repository_skills;

public class and_a_folder_became_a_link_and_the_synchronization_was_interrupted : given.a_project_with_repository_skills
{
    SyncResult _again = null!;

    void Establish()
    {
        WriteRepositorySkill(".agents/skills", "local", OwnSkill);
        InstallAll();
        Directory.Delete(Absolute(".agents/skills"), true);
        InterruptAt("write", "ai.manifest.json");
    }

    void Because()
    {
        _result = InstallAll();
        _again = InstallAll();
    }

    [Fact] void should_not_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_link_the_shared_folder_to_the_corpus() => LinkTarget(".agents/skills").ShouldEqual("../.cratis/ai/skills");
    [Fact] void should_link_the_other_harnesses_to_the_corpus() => _otherHarnessSkills.All(path => LinkTarget(path) == "../.cratis/ai/skills").ShouldBeTrue();
    [Fact] void should_not_conflict_on_the_next_update() => _again.Conflicts.ShouldBeEmpty();
}
