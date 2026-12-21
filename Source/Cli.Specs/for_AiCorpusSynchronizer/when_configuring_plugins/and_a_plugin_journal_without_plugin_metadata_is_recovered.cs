// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_journal_without_plugin_metadata_is_recovered : given.a_corpus_and_a_local_plugin
{
    AiInstallationManifest _raw;

    void Establish()
    {
        var stop = Path.Combine("skills", "review", "references", "guide.md");
        given.a_synchronization_interrupted_after_the_first_asset.Interrupt(_project, _corpus, Selection, stop);

        // A CLI that installs plugins but writes version 1 journals without plugin metadata left this journal.
        var journalPath = Path.Combine(Cratis, "ai.journal.json");
        var journal = JsonNode.Parse(File.ReadAllText(journalPath))!.AsObject();
        journal[nameof(AiSyncJournalDocument.Version)] = 1;
        journal.Remove(nameof(AiSyncJournalDocument.Plugins));
        File.WriteAllText(journalPath, journal.ToJsonString());

        // The retry recovers the plugin skill into the manifest, then dies before it completes.
        given.a_synchronization_interrupted_after_the_first_asset.Interrupt(_project, _corpus, Selection, stop);
    }

    void Because() => _raw = JsonSerializer.Deserialize<AiInstallationManifest>(File.ReadAllText(ManifestPath))!;

    [Fact] void should_own_the_recovered_plugin_skill() => _raw.Files.ShouldContain(file => file.Destination == "skills/review/SKILL.md");
    [Fact] void should_carry_the_entry_older_clis_refuse() => Assert.Single(_raw.Files, file => string.IsNullOrEmpty(file.Hash));

    [Fact]
    void should_be_refused_by_the_validation_of_older_clis()
    {
        var exception = Catch.Exception(() => AiOwnershipPlan.Create(new DirectoryInfo(_project), new(_raw, [], []), new AiFileOperations(true)));
        exception.ShouldBeOfExactType<AiMcpConfigurationInvalid>();
    }
}
