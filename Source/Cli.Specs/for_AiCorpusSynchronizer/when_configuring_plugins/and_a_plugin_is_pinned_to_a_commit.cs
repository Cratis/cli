// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_is_pinned_to_a_commit : given.a_corpus_and_a_tagged_git_plugin
{
    SyncResult _result;
    protected override string Ref => _firstCommit;

    void Establish() => MoveTag();

    void Because() => _result = Update();

    [Fact] void should_not_report_conflicts() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_keep_the_pinned_revision() => RecordedRevision.ShouldEqual(_firstCommit);
}
