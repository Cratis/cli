// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_the_plugins_section_is_invalid : given.a_corpus_and_a_local_plugin
{
    Exception? _exception;

    void Establish() => WriteConfiguration("""[{"name":"acme","source":"-uexploit"}]""");
    void Because() => _exception = Catch.Exception(() => Install());

    [Fact] void should_refuse_the_configuration() => _exception.ShouldBeOfExactType<AiMcpConfigurationInvalid>();
    [Fact] void should_change_nothing() => File.Exists(ManifestPath).ShouldBeFalse();
}
