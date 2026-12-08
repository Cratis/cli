// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_preserving_repository_skills;

public class and_a_dry_run_is_requested : given.a_project_with_repository_skills
{
    string _manifestBefore = null!;

    void Establish()
    {
        InstallAll();
        ReplaceSharedLinkWithFolder();
        _manifestBefore = File.ReadAllText(ManifestFile);
    }

    void Because() => _result = InstallAll(dryRun: true);

    [Fact] void should_not_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_not_link_into_the_folder() => Directory.Exists(Absolute(".agents/skills/example")).ShouldBeFalse();
    [Fact] void should_leave_the_other_harnesses_alone() => LinkTarget(".claude/skills").ShouldEqual("../.cratis/ai/skills");
    [Fact] void should_not_rewrite_the_manifest() => File.ReadAllText(ManifestFile).ShouldEqual(_manifestBefore);
    [Fact] void should_list_the_planned_links() => _result.Actions.ShouldContain(action => action.Contains(".agents/skills/example", StringComparison.Ordinal));
}
