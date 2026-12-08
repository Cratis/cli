// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_preserving_repository_skills;

public class and_force_is_requested : given.a_project_with_repository_skills
{
    void Establish()
    {
        InstallAll();
        ReplaceSharedLinkWithFolder();
    }

    void Because() => _result = InstallAll(force: true);

    [Fact] void should_not_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_keep_the_repository_skill() => ReadOwn(".agents/skills/local").ShouldEqual(OwnSkill);
    [Fact] void should_keep_the_folder_a_real_directory() => LinkTarget(".agents/skills").ShouldBeNull();
}
