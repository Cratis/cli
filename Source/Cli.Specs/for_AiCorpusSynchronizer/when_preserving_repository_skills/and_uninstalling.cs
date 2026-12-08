// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_preserving_repository_skills;

public class and_uninstalling : given.a_project_with_repository_skills
{
    void Establish()
    {
        WriteRepositorySkill(".agents/skills", "local", OwnSkill);
        InstallAll();
    }

    void Because() => _result = AiCorpusSynchronizer.Uninstall(_project, force: true);

    [Fact] void should_not_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_keep_the_repository_skill() => ReadOwn(".agents/skills/local").ShouldEqual(OwnSkill);
    [Fact] void should_remove_the_per_skill_links() => Directory.Exists(Absolute(".agents/skills/example")).ShouldBeFalse();
    [Fact] void should_remove_the_harness_links() => _otherHarnessSkills.Any(path => LinkTarget(path) is not null).ShouldBeFalse();
}
