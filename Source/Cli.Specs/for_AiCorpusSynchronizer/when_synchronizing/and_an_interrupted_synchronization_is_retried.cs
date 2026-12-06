// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_an_interrupted_synchronization_is_retried : given.a_synchronization_interrupted_after_the_first_asset
{
    void Because() => _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration);

    [Fact] void should_have_been_interrupted_with_only_the_first_asset_written() => _onlyTheFirstAssetWasWritten.ShouldBeTrue();
    [Fact] void should_report_no_conflicts() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_install_the_remaining_assets() => (File.Exists(Installed("general.md")) && File.Exists(Installed("scoped.md"))).ShouldBeTrue();
    [Fact] void should_own_the_asset_written_before_the_interruption() => InstalledManifest.ShouldContain("agents/screenplay-modeler.md");
    [Fact] void should_leave_nothing_modified() => AiCorpusSynchronizer.Status(_project).ModifiedFiles.ShouldBeEmpty();
    [Fact] void should_remove_the_journal() => File.Exists(Journal).ShouldBeFalse();
    [Fact] void should_not_report_the_leftover_lock_file() => AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration).Conflicts.ShouldBeEmpty();
}
