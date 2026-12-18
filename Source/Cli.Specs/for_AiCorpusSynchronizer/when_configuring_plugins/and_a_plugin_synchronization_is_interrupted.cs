// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_synchronization_is_interrupted : given.a_corpus_and_a_local_plugin
{
    int _version;

    string Journal => Path.Combine(Cratis, "ai.journal.json");

    void Because()
    {
        given.a_synchronization_interrupted_after_the_first_asset.Interrupt(_project, _corpus, Selection, Path.Combine("skills", "review", "references", "guide.md"));
        _version = JsonDocument.Parse(File.ReadAllText(Journal)).RootElement.GetProperty("Version").GetInt32();
    }

    [Fact] void should_write_a_journal_version_older_clis_refuse() => _version.ShouldEqual(2);
    [Fact] void should_not_have_written_the_manifest() => File.Exists(ManifestPath).ShouldBeFalse();
}
