// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_an_interrupted_installation_had_resolved_the_plugin_as_a_tag : given.a_corpus_and_a_tagged_git_plugin
{
    SyncResult _result;

    protected override void InstallInitialPlugin()
    {
        given.a_synchronization_interrupted_after_the_first_asset.Interrupt(_project, _corpus, Selection, Path.GetFileName(ManifestPath));
        File.Exists(ManifestPath).ShouldBeFalse();
        File.ReadAllText(ManagedReview).ShouldContain(FirstSkill);
    }

    void Establish() => ReplaceTagWithBranch();

    void Because() => _result = Update();

    [Fact] void should_refuse_the_branch_against_the_recovered_tag() => _result.Conflicts.Count.ShouldEqual(1);
    [Fact] void should_record_the_recovered_plugin() => RecordedRevision.ShouldEqual(_firstCommit);
    [Fact] void should_keep_the_recovered_skill() => File.ReadAllText(ManagedReview).ShouldContain(FirstSkill);
}
