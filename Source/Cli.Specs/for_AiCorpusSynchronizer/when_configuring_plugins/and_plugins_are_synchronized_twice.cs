// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text.Json;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_plugins_are_synchronized_twice : given.a_corpus_and_a_local_plugin
{
    SyncResult _first;
    SyncResult _second;
    AiInstallationManifest _before;
    Dictionary<string, string> _hashes;

    void Establish()
    {
        _first = Install();
        _before = ReadManifest();
        _hashes = ManagedHashes();
    }

    void Because() => _second = Update();

    [Fact] void should_keep_the_same_managed_file_bytes() => ManagedHashes().ShouldEqual(_hashes);
    [Fact] void should_keep_file_ownership_and_recorded_hashes() => ReadManifest().Files.ShouldEqual(_before.Files);
    [Fact] void should_keep_harness_ownership() => ReadManifest().Integrations.ShouldEqual(_before.Integrations);
    [Fact] void should_report_no_collisions() => _second.Conflicts.ShouldBeEmpty();
    [Fact] void should_report_no_new_warnings() => (_second.Warnings ?? []).ShouldEqual(_first.Warnings ?? []);

    [Fact]
    void should_keep_the_plugin_skill_installed()
    {
        File.Exists(ManagedReview).ShouldBeTrue();
        Assert.Single(AiCorpusSynchronizer.Status(_project).Plugins!).Skills.ShouldEqual<string>("review");
    }

    AiInstallationManifest ReadManifest() => JsonSerializer.Deserialize<AiInstallationManifest>(File.ReadAllText(ManifestPath))!;

    Dictionary<string, string> ManagedHashes() => Directory.EnumerateFiles(Managed(string.Empty), "*", SearchOption.AllDirectories)
        .ToDictionary(path => path, path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), StringComparer.Ordinal);
}
