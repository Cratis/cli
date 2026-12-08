// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_preserving_repository_skills;

public class and_the_repository_folder_is_removed : given.a_project_with_repository_skills
{
    void Establish()
    {
        WriteRepositorySkill(".agents/skills", "local", OwnSkill);
        InstallAll();
        Directory.Delete(Absolute(".agents/skills"), true);
    }

    void Because() => _result = InstallAll();

    [Fact] void should_not_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_link_the_shared_path_to_the_corpus() => LinkTarget(".agents/skills").ShouldEqual("../.cratis/ai/skills");
    [Fact] void should_relink_the_other_harnesses_to_the_corpus() => _otherHarnessSkills.All(path => LinkTarget(path) == "../.cratis/ai/skills").ShouldBeTrue();
}
