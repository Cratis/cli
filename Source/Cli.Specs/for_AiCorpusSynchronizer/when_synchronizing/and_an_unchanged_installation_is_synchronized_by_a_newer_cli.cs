// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_an_unchanged_installation_is_synchronized_by_a_newer_cli : given.a_pi_corpus
{
    string _before;

    void Establish()
    {
        AddAdapter();
        AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration, new AiCorpusExecution(false, new(false), RunningCliVersion: "3.1.0+build.1"));
        _before = InstalledManifest;
    }

    void Because() => _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration, new AiCorpusExecution(false, new(false), RunningCliVersion: "3.2.0+build.2"));

    [Fact] void should_leave_the_manifest_byte_identical() => InstalledManifest.ShouldEqual(_before);
    [Fact] void should_have_no_conflicts() => _result.Conflicts.ShouldBeEmpty();
}
