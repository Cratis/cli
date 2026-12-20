// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_skills_carry_third_party_credits : given.a_corpus_with_skill_credits
{
    string _notices = null!;

    void Establish()
    {
        WriteRepositorySkill(".agents/skills", "local", OwnSkill);
        WriteSkillFile("review/SKILL.md", "# Pi review", "harnesses/pi/skills");
        WriteSkillFile("review/LICENSE", ReviewLicense, "harnesses/pi/skills");
        WriteSkillFile("review/references/provenance.md", ReviewProvenance, "harnesses/pi/skills");
    }

    void Because()
    {
        _result = InstallAll();
        _notices = File.ReadAllText(Notices);
    }

    [Fact] void should_install_without_conflicts() => _result.Conflicts.ShouldBeEmpty();

    [Theory]
    [InlineData("LICENSE")]
    [InlineData("references/provenance.md")]
    void should_not_install_credit_files_in_skill_folders(string file) =>
        _otherHarnessSkills.Concat([".agents/skills", ".cratis/ai/skills", ".cratis/ai/harnesses/pi/skills"])
            .SelectMany(root => new[] { "review", "audit", "example" }.Select(skill => Absolute($"{root}/{skill}/{file}")))
            .Where(File.Exists).ShouldBeEmpty();

    [Fact] void should_keep_the_license_verbatim() => _notices.ShouldContain(ReviewLicense);
    [Fact] void should_keep_provenance_verbatim() => _notices.ShouldContain(ReviewProvenance);
    [Fact] void should_include_provenance_even_when_the_license_matches_the_corpus() => _notices.ShouldContain(AuditProvenance);

    [Fact] void should_list_only_skills_with_credits_in_name_order() =>
        _notices.Split('\n').Where(line => line.StartsWith("## ", StringComparison.Ordinal)).ToArray().ShouldEqual(["## audit", "## review"]);

    [Fact] void should_record_the_notices_as_managed() =>
        ReadManifest().Files.Any(file => file.Destination == "THIRD-PARTY-NOTICES.md").ShouldBeTrue();
}
