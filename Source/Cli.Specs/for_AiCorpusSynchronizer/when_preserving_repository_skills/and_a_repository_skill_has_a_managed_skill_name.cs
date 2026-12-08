// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_preserving_repository_skills;

public class and_a_repository_skill_has_a_managed_skill_name : given.a_project_with_repository_skills
{
    const string Own = "---\nname: example\ndescription: Mine\n---\n# Mine";
    readonly List<SyncResult> _results = [];

    void Establish() => WriteRepositorySkill(".agents/skills", "example", Own);

    void Because()
    {
        _results.Add(InstallAll());
        _results.Add(InstallAll(force: true));
    }

    [Fact] void should_not_conflict() => _results.TrueForAll(result => result.Conflicts.Count == 0).ShouldBeTrue();
    [Fact] void should_keep_the_repository_skill_content() => ReadOwn(".agents/skills/example").ShouldEqual(Own);
    [Fact] void should_not_replace_it_with_a_link() => LinkTarget(".agents/skills/example").ShouldBeNull();
    [Fact] void should_warn_about_the_clash() => _results[0].Warnings.ShouldContain(warning => warning.Contains("'.agents/skills/example'", StringComparison.Ordinal));
    [Fact] void should_not_record_the_repository_skill() => File.ReadAllText(ManifestFile).ShouldNotContain(".agents/skills/example");
    [Fact] void should_still_link_the_other_managed_skill() => LinkTarget(".agents/skills/review").ShouldEqual("../../.cratis/ai/skills/review");
}
