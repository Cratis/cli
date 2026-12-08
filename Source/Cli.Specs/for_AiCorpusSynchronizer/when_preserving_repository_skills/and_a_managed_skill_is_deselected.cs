// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_preserving_repository_skills;

public class and_a_managed_skill_is_deselected : given.a_project_with_repository_skills
{
    void Establish()
    {
        WriteRepositorySkill(".agents/skills", "local", OwnSkill);
        InstallAll();
        var catalog = Path.Combine(_corpus, ".cratis", "ai", "profile-catalog.json");
        File.WriteAllText(catalog, File.ReadAllText(catalog).Replace("[\"example\",\"review\"]", "[\"example\"]"));
    }

    void Because() => _result = InstallAll();

    [Fact] void should_not_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_remove_the_stale_link() => Directory.Exists(Absolute(".agents/skills/review")).ShouldBeFalse();
    [Fact] void should_keep_the_remaining_link() => LinkTarget(".agents/skills/example").ShouldEqual("../../.cratis/ai/skills/example");
    [Fact] void should_keep_the_repository_skill() => ReadOwn(".agents/skills/local").ShouldEqual(OwnSkill);
}
