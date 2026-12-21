// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_tag_has_moved : given.a_corpus_and_a_tagged_git_plugin
{
    (string Path, string Kind, string Content)[] _before;
    SyncResult _result;

    void Establish()
    {
        MoveTag();
        _before = Snapshot();
    }

    void Because() => _result = Update();

    [Fact] void should_report_the_moved_tag() => _result.Conflicts.ShouldEqual<string>(Refusal);
    [Fact] void should_leave_the_project_unchanged() => Snapshot().ShouldEqual<(string Path, string Kind, string Content)>(_before);
    [Fact] void should_keep_the_installed_revision() => RecordedRevision.ShouldEqual(_firstCommit);
    [Fact] void should_keep_the_installed_skill() => File.ReadAllText(ManagedReview).ShouldContain(FirstSkill);
}
