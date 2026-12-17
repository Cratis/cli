// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_source_is_missing : given.a_corpus_and_a_local_plugin
{
    Exception? _exception;

    void Establish()
    {
        Install();
        Directory.Delete(PluginRoot, true);
    }

    void Because() => _exception = Catch.Exception(() => Update());

    [Fact] void should_refuse_the_update() => _exception.ShouldNotBeNull();
    [Fact] void should_keep_the_installed_plugin_skill() => File.Exists(ManagedReview).ShouldBeTrue();
}
