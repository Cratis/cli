// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_local_plugin_source_is_a_directory_link : given.a_corpus_and_a_local_plugin
{
    bool _linkCreated;
    Exception? _exception;

    void Establish()
    {
        var outside = Path.Combine(_corpus, "outside");
        Directory.Move(PluginRoot, outside);
        try
        {
            Directory.CreateSymbolicLink(PluginRoot, outside);
            _linkCreated = true;
        }
        catch (Exception error) when (error is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            // Link creation is not permitted on every host.
        }
    }

    void Because() => _exception = Catch.Exception(() => Install());

    [Fact]
    void should_refuse_the_linked_source_without_writing_a_manifest()
    {
        Assert.SkipUnless(_linkCreated, "The host does not permit directory symbolic links.");
        _exception.ShouldBeOfExactType<AiMcpConfigurationInvalid>();
        File.Exists(ManifestPath).ShouldBeFalse();
    }
}
