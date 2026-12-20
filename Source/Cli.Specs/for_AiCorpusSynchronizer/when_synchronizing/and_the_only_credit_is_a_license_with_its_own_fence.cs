// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_the_only_credit_is_a_license_with_its_own_fence : given.a_corpus_with_skill_credits
{
    const string ThirdPartyLicense = "Copyright © Example Authors\r\n\r\n```\nRedistribution permitted.  \r\n```\nKeep this credit.\t";
    (string Skill, string[] Credits) _section;

    void Establish()
    {
        RetireSkills("audit", "review");
        WriteSkillFile("example/LICENSE", ThirdPartyLicense);
    }

    void Because()
    {
        InstallAll();
        _section = ReadNoticeSections().Single();
    }

    [Fact] void should_include_the_skill_even_without_provenance() => _section.Skill.ShouldEqual("example");

    [Fact] void should_keep_the_license_byte_for_byte_inside_a_longer_fence() =>
        Encoding.UTF8.GetBytes(_section.Credits.Single()).ShouldEqual(Encoding.UTF8.GetBytes(ThirdPartyLicense));
}
