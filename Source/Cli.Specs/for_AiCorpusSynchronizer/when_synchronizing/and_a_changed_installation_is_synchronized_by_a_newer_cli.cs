// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_a_changed_installation_is_synchronized_by_a_newer_cli : given.a_pi_corpus
{
    void Establish() => AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration, new AiCorpusExecution(false, new(false), RunningCliVersion: "3.1.0+build.1"));

    void Because()
    {
        AddAdapter();
        _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration, new AiCorpusExecution(false, new(false), RunningCliVersion: "3.2.0+build.2"));
    }

    [Fact] void should_record_the_running_version_without_build_metadata() => JsonSerializer.Deserialize<AiInstallationManifest>(InstalledManifest)!.WrittenByCli.ShouldEqual("3.2.0");
    [Fact] void should_have_no_conflicts() => _result.Conflicts.ShouldBeEmpty();
}
