// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_has_an_unknown_property : given.a_corpus_and_a_local_plugin
{
    Exception? _exception;

    void Establish() => WriteConfiguration("""[{"name":"acme","source":"./tools/acme","skils":["review"]}]""");
    void Because() => _exception = Catch.Exception(() => Install());

    [Fact] void should_refuse_the_configuration() => _exception.ShouldBeOfExactType<AiMcpConfigurationInvalid>();
}
