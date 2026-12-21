// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_plugins_are_installed : given.a_corpus_and_a_local_plugin
{
    AiInstallationManifest _raw;

    void Because()
    {
        Install();
        _raw = JsonSerializer.Deserialize<AiInstallationManifest>(File.ReadAllText(ManifestPath))!;
    }

    [Fact] void should_record_the_plugin_schema_version() => _raw.SchemaVersion.ShouldEqual("2.0");

    [Fact]
    void should_record_an_entry_older_clis_refuse()
    {
        var guard = Assert.Single(_raw.Files, file => string.IsNullOrEmpty(file.Hash));
        guard.Destination.ShouldContain("cratis update");
    }

    [Fact]
    void should_be_refused_by_the_validation_of_older_clis()
    {
        var exception = Catch.Exception(() => AiOwnershipPlan.Create(new DirectoryInfo(_project), new(_raw, [], []), new AiFileOperations(true)));
        exception.ShouldBeOfExactType<AiMcpConfigurationInvalid>();
        exception!.Message.ShouldContain("cratis update");
    }

    [Fact] void should_report_no_modified_files() => AiCorpusSynchronizer.Status(_project).ModifiedFiles.ShouldBeEmpty();
}
