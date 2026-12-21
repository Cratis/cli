// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_is_removed_from_the_configuration : given.a_corpus_and_a_local_plugin
{
    void Establish()
    {
        Install();
        WriteConfiguration(null);
    }

    void Because() => Update();

    [Fact] void should_record_no_plugins() => (AiCorpusSynchronizer.Status(_project).Plugins ?? []).ShouldBeEmpty();
    [Fact] void should_remove_the_plugin_skill() => File.Exists(ManagedReview).ShouldBeFalse();

    [Fact]
    void should_not_mark_the_manifest_for_newer_clis()
    {
        var raw = JsonSerializer.Deserialize<AiInstallationManifest>(File.ReadAllText(ManifestPath))!;
        raw.SchemaVersion.ShouldBeNull();
        raw.Files.Where(file => string.IsNullOrEmpty(file.Hash)).ShouldBeEmpty();
    }
}
