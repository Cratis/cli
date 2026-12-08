// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_preserving_repository_skills;

public class and_a_link_became_a_folder_and_the_synchronization_was_interrupted : given.a_project_with_repository_skills
{
    SyncResult _again = null!;

    void Establish()
    {
        InstallAll();
        ReplaceSharedLinkWithFolder();
        InterruptAtLink(".agents/skills/review");
    }

    void Because()
    {
        _result = InstallAll();
        _again = InstallAll();
    }

    [Fact] void should_not_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_keep_the_repository_skill() => ReadOwn(".agents/skills/local").ShouldEqual(OwnSkill);
    [Fact] void should_link_every_managed_skill() => new[] { "example", "review" }.All(name => LinkTarget($".agents/skills/{name}") == $"../../.cratis/ai/skills/{name}").ShouldBeTrue();
    [Fact] void should_not_conflict_on_the_next_update() => _again.Conflicts.ShouldBeEmpty();
}
