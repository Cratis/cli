// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_preserving_repository_skills;

public class and_an_installed_skills_link_was_replaced_by_a_folder : given.a_project_with_repository_skills
{
    AiStatus _status = null!;
    SyncResult _again = null!;

    void Establish()
    {
        InstallAll();
        ReplaceSharedLinkWithFolder();
    }

    void Because()
    {
        _status = AiCorpusSynchronizer.Status(_project);
        _result = InstallAll();
        _again = InstallAll();
    }

    [Fact] void should_not_report_the_folder_as_modified() => _status.ModifiedFiles.ShouldNotContain(".agents/skills");
    [Fact] void should_not_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_warn_that_the_folder_is_released() => _result.Warnings.ShouldContain(warning => warning.Contains("'.agents/skills'", StringComparison.Ordinal));
    [Fact] void should_keep_the_repository_skill() => ReadOwn(".agents/skills/local").ShouldEqual(OwnSkill);
    [Fact] void should_add_the_managed_skill_links() => LinkTarget(".agents/skills/review").ShouldEqual("../../.cratis/ai/skills/review");
    [Fact] void should_relink_the_other_harnesses_to_the_folder() => _otherHarnessSkills.All(path => LinkTarget(path) == "../.agents/skills").ShouldBeTrue();
    [Fact] void should_not_conflict_on_the_next_update() => _again.Conflicts.ShouldBeEmpty();
}
