// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_the_journal_has_an_unknown_version : given.a_synchronization_interrupted_after_the_first_asset
{
    const string Newer = "{\"Version\":99,\"Operations\":[],\"Later\":true}";
    Exception _error = null!;

    void Establish() => File.WriteAllText(Journal, Newer);

    void Because() => _error = Catch.Exception(() => AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration, force: true));

    [Fact] void should_refuse_to_synchronize() => _error.ShouldBeOfExactType<AiMcpConfigurationInvalid>();
    [Fact] void should_keep_the_journal() => File.ReadAllText(Journal).ShouldEqual(Newer);
    [Fact] void should_not_install_anything() => File.Exists(Installed("general.md")).ShouldBeFalse();
}
