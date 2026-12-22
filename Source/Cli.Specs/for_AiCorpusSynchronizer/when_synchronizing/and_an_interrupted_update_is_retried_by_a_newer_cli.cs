// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text.Json;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_an_interrupted_update_is_retried_by_a_newer_cli : given.a_pi_corpus
{
    const string UpdatedRule = "# Updated shared rule";
    string _revision = null!;
    string _interruptedRuleHash = null!;
    AiInstallationManifest _manifest = null!;

    void Establish()
    {
        AddAdapter();
        AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration, new AiCorpusExecution(false, new(false), RunningCliVersion: "3.1.0+build.1"));
        _revision = JsonSerializer.Deserialize<AiInstallationManifest>(InstalledManifest)!.SourceRevision;
        File.WriteAllText(Path.Combine(_corpus, AiCorpusSynchronizer.ManagedRoot, "rules", "general.md"), UpdatedRule);
        given.a_synchronization_interrupted_after_the_first_asset.Interrupt(_project, _corpus, Configuration, "ai.manifest.json");
        File.ReadAllText(Installed("general.md")).ShouldContain(UpdatedRule);
        _interruptedRuleHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Installed("general.md"))));
    }

    void Because()
    {
        _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration, new AiCorpusExecution(false, new(false), RunningCliVersion: "3.2.0+build.2"));
        _manifest = JsonSerializer.Deserialize<AiInstallationManifest>(InstalledManifest)!;
    }

    [Fact] void should_record_the_updated_rule_hash() => _manifest.Files.Single(file => file.Destination == "rules/general.md").Hash.ShouldEqual(_interruptedRuleHash);
    [Fact] void should_record_the_recovering_cli_version() => _manifest.WrittenByCli.ShouldEqual("3.2.0");
    [Fact] void should_keep_the_same_corpus_revision() => _manifest.SourceRevision.ShouldEqual(_revision);
    [Fact] void should_have_no_conflicts() => _result.Conflicts.ShouldBeEmpty();
}
