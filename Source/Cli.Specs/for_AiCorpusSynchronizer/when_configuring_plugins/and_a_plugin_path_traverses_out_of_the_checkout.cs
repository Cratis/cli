// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_path_traverses_out_of_the_checkout : given.a_corpus_and_a_local_plugin
{
    Exception? _error;

    void Establish() => WriteConfiguration("""[{"name":"acme","source":"./tools/acme","path":"pack/../.."}]""");
    void Because() => _error = Catch.Exception(() => Install());

    [Fact] void should_refuse_the_install_without_writing_a_manifest()
    {
        _error.ShouldBeOfExactType<AiMcpConfigurationInvalid>();
        File.Exists(ManifestPath).ShouldBeFalse();
    }
}
