// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_a_file_was_edited_after_an_interruption : given.a_synchronization_interrupted_after_the_first_asset
{
    const string Edited = "# Edited by the user after the interruption";
    string _journal = null!;

    void Establish()
    {
        File.WriteAllText(FirstAsset, Edited);
        _journal = File.ReadAllText(Journal);
    }

    void Because() => _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration, force: true);

    [Fact] void should_report_the_edited_file() => _result.Conflicts.Single().StartsWith("agents/screenplay-modeler.md ", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_leave_the_edit_untouched_even_when_forced() => File.ReadAllText(FirstAsset).ShouldEqual(Edited);
    [Fact] void should_not_change_other_files() => (_result.Actions.Count == 0 && !File.Exists(Installed("general.md"))).ShouldBeTrue();
    [Fact] void should_keep_the_journal() => File.ReadAllText(Journal).ShouldEqual(_journal);
}
