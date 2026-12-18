// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_synchronization_without_plugins_is_interrupted : given.a_corpus_and_a_local_plugin
{
    int _version;

    void Establish() => WriteConfiguration(null);

    void Because()
    {
        given.a_synchronization_interrupted_after_the_first_asset.Interrupt(_project, _corpus, Selection, Path.Combine("skills", "example", "SKILL.md"));
        _version = JsonDocument.Parse(File.ReadAllText(Path.Combine(Cratis, "ai.journal.json"))).RootElement.GetProperty("Version").GetInt32();
    }

    [Fact] void should_keep_the_journal_version_older_clis_recover() => _version.ShouldEqual(1);
}
