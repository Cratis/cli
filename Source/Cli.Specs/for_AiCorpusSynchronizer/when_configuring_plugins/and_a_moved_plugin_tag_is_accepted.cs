// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_moved_plugin_tag_is_accepted : given.a_corpus_and_a_tagged_git_plugin
{
    SyncResult _result;

    void Establish() => MoveTag();

    void Because() => _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, AiCorpusSynchronizer.ReadConfiguration(_project), new AiCorpusExecution(false, new(false), AcceptMovedTags: true));

    [Fact] void should_not_report_conflicts() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_record_the_new_revision() => RecordedRevision.ShouldEqual(_secondCommit);
    [Fact] void should_install_the_new_skill() => File.ReadAllText(ManagedReview).ShouldContain(SecondSkill);
    [Fact] void should_warn_about_the_moved_tag() => _result.Warnings.ShouldContain(warning => warning.Contains("'acme' tag 'v1'", StringComparison.Ordinal));
}
