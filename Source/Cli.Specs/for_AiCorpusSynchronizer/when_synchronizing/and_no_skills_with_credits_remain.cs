// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_no_skills_with_credits_remain : given.a_corpus_with_skill_credits
{
    void Establish()
    {
        InstallAll();
        RetireSkills("audit", "review");
    }

    void Because() => _result = InstallAll();

    [Fact] void should_update_without_conflicts() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_remove_the_stale_notices() => File.Exists(Notices).ShouldBeFalse();
    [Fact] void should_no_longer_track_notices_as_managed() =>
        ReadManifest().Files.Any(file => file.Destination == "THIRD-PARTY-NOTICES.md").ShouldBeFalse();
}
