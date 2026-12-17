// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_file_becomes_a_link_before_installation : given.a_corpus_and_a_local_plugin
{
    bool _linkCreated;
    Exception? _error;

    void Because()
    {
        var corpusSkill = Path.Combine("skills", "example", "SKILL.md");
        var operations = new AiFileOperations(false)
        {
            ObserveDestination = (kind, path) =>
            {
                if (kind != "write" || !path.EndsWith(corpusSkill, StringComparison.Ordinal)) return;
                var source = Path.Combine(PluginRoot, "skills", "review", "SKILL.md");
                var link = Path.Combine(PluginRoot, "replacement.md");
                try
                {
                    File.CreateSymbolicLink(link, ConfigurationPath);
                    File.Move(link, source, overwrite: true);
                    _linkCreated = true;
                }
                catch (Exception error) when (error is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
                {
                    // Link creation is not permitted on every host.
                }
            }
        };
        _error = Catch.Exception(() => AiCorpusSynchronizer.Synchronize(_project, _corpus, Selection, new AiCorpusExecution(false, operations)));
    }

    [Fact]
    void should_refuse_to_copy_the_link()
    {
        Assert.SkipUnless(_linkCreated, "The host does not permit symbolic links.");
        _error.ShouldBeOfExactType<AiMcpConfigurationInvalid>();
        File.Exists(ManagedReview).ShouldBeFalse();
    }
}
