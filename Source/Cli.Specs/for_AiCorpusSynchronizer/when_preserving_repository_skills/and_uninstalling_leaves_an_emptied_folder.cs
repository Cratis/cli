// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_preserving_repository_skills;

public class and_uninstalling_leaves_an_emptied_folder : given.a_project_with_repository_skills
{
    void Establish()
    {
        Directory.CreateDirectory(Absolute(".agents/skills"));
        InstallAll();
    }

    void Because() => _result = AiCorpusSynchronizer.Uninstall(_project, force: true);

    [Fact] void should_not_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_keep_the_repository_folder() => Directory.Exists(Absolute(".agents/skills")).ShouldBeTrue();
    [Fact] void should_remove_the_per_skill_links() => Directory.GetFileSystemEntries(Absolute(".agents/skills")).ShouldBeEmpty();
}
