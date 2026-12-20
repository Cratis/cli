// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_the_corpus_license_is_missing : given.a_corpus_with_skill_credits
{
    (string Skill, string[] Credits)[] _sections = null!;

    void Establish() => File.Delete(Path.Combine(_corpus, "LICENSE"));

    void Because()
    {
        InstallAll();
        _sections = ReadNoticeSections();
    }

    [Theory]
    [InlineData("audit", CorpusLicense)]
    [InlineData("audit", AuditProvenance)]
    [InlineData("example", ExampleLicense)]
    [InlineData("review", ReviewLicense)]
    [InlineData("review", ReviewProvenance)]
    void should_keep_each_skills_credit_verbatim(string skill, string credit) =>
        _sections.Single(section => section.Skill == skill).Credits.ShouldContain(credit);
}
