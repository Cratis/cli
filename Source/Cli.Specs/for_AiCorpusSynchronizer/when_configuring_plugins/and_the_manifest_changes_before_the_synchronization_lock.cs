// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_the_manifest_changes_before_the_synchronization_lock : given.a_corpus_and_a_tagged_git_plugin
{
    string _previousManifest;
    SyncResult _result;

    void Establish()
    {
        _previousManifest = File.ReadAllText(ManifestPath);
        MoveTag();

        // At the start of the next sync the manifest appears to already record the fetched revision.
        File.WriteAllText(ManifestPath, _previousManifest.Replace(_firstCommit, _secondCommit, StringComparison.Ordinal));
    }

    void Because()
    {
        var operations = new AiFileOperations(false)
        {
            BeforeJournalLock = () => File.WriteAllText(ManifestPath, _previousManifest)
        };
        _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, Selection, new AiCorpusExecution(false, operations));
    }

    [Fact] void should_refuse_the_revision_change_against_the_manifest_at_lock_time() => _result.Conflicts.Count.ShouldEqual(1);
    [Fact] void should_keep_the_manifest_seen_under_the_lock() => File.ReadAllText(ManifestPath).ShouldEqual(_previousManifest);
    [Fact] void should_leave_the_installed_skill_unchanged() => File.ReadAllText(ManagedReview).ShouldContain(FirstSkill);
}
