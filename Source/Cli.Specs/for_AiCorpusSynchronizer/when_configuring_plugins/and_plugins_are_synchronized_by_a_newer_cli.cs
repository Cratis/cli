// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_plugins_are_synchronized_by_a_newer_cli : given.a_corpus_and_a_local_plugin
{
    void Establish() => AiCorpusSynchronizer.Synchronize(_project, _corpus, Selection, new AiCorpusExecution(false, new(false), RunningCliVersion: "3.1.0+build.1"));

    void Because() => AiCorpusSynchronizer.Synchronize(_project, _corpus, AiCorpusSynchronizer.Status(_project).Configuration, new AiCorpusExecution(false, new(false), RunningCliVersion: "3.2.0+build.2"));

    [Fact] void should_record_the_running_version_without_build_metadata() => JsonSerializer.Deserialize<AiInstallationManifest>(File.ReadAllText(ManifestPath))!.WrittenByCli.ShouldEqual("3.2.0");
}
