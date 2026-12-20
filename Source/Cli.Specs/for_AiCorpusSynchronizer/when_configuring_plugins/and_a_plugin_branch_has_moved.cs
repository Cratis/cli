// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_branch_has_moved : given.a_corpus_and_a_tagged_git_plugin
{
    SyncResult _result;
    protected override string Ref => "release";

    void Establish() => AdvanceBranch();

    void Because() => _result = Update();

    [Fact] void should_not_report_conflicts() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_record_the_new_revision() => RecordedRevision.ShouldEqual(_secondCommit);
    [Fact] void should_keep_recording_the_ref_as_a_branch() => RecordedPlugin.RefKind.ShouldEqual("branch");
}
