// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_preserving_repository_skills;

public class and_a_harness_skills_folder_is_repository_owned : given.a_project_with_repository_skills
{
    void Establish() => WriteRepositorySkill(".claude/skills", "own", OwnSkill);

    void Because() => _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, AllHarnesses with { Harnesses = ["claude", "pi"] });

    [Fact] void should_not_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_link_the_managed_skill_into_the_folder() => LinkTarget(".claude/skills/example").ShouldEqual("../../.cratis/ai/skills/example");
    [Fact] void should_keep_the_repository_skill() => ReadOwn(".claude/skills/own").ShouldEqual(OwnSkill);
    [Fact] void should_keep_linking_the_other_harness_to_the_corpus() => LinkTarget(".pi/skills").ShouldEqual("../.cratis/ai/skills");
}
