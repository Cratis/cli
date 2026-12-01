// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_an_interrupted_synchronization_is_dry_run : given.a_synchronization_interrupted_after_the_first_asset
{
    IReadOnlyDictionary<string, string> _before = null!;
    IReadOnlyDictionary<string, string> _after = null!;

    void Establish() => _before = Fingerprint();

    void Because()
    {
        _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration, dryRun: true);
        _after = Fingerprint();
    }

    [Fact] void should_have_a_pending_journal() => _before.Keys.ShouldContain(Path.Combine(".cratis", "ai.journal.json"));
    [Fact] void should_report_no_conflicts() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_report_the_recovery_and_the_remaining_changes() => _result.Actions.Count.ShouldEqual(AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration).Actions.Count);
    [Fact] void should_change_nothing_on_disk() => _after.ShouldEqual(_before);
}
