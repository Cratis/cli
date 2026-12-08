// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_preserving_repository_skills;

public class and_agents_skills_is_a_repository_folder : given.a_project_with_repository_skills
{
    AiStatus _status = null!;

    void Establish() => WriteRepositorySkill(".agents/skills", "local", OwnSkill);

    void Because()
    {
        _result = InstallAll();
        _status = AiCorpusSynchronizer.Status(_project);
    }

    [Fact] void should_not_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_keep_the_repository_skill() => ReadOwn(".agents/skills/local").ShouldEqual(OwnSkill);
    [Fact] void should_link_each_managed_skill_into_the_folder() => LinkTarget(".agents/skills/example").ShouldEqual("../../.cratis/ai/skills/example");
    [Fact] void should_link_every_other_harness_to_the_folder() => _otherHarnessSkills.All(path => LinkTarget(path) == "../.agents/skills").ShouldBeTrue();
    [Fact] void should_let_every_harness_read_both_skill_sets() => _otherHarnessSkills.All(path => File.Exists(Absolute(path + "/local/SKILL.md")) && File.Exists(Absolute(path + "/example/SKILL.md"))).ShouldBeTrue();
    [Fact] void should_not_record_the_folder() => File.ReadAllText(ManifestFile).ShouldNotContain("\"Path\":\".agents/skills\"");
    [Fact] void should_not_record_the_repository_skill() => File.ReadAllText(ManifestFile).ShouldNotContain(".agents/skills/local");
    [Fact] void should_report_no_modified_files() => _status.ModifiedFiles.ShouldBeEmpty();
}
