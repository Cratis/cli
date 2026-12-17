// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_contains_a_link : given.a_corpus_and_a_local_plugin
{
    SyncResult _result;
    bool _linksCreated;

    void Establish()
    {
        var sentinel = Path.Combine(_corpus, "secret.md");
        File.WriteAllText(sentinel, "# Not from the plugin");
        try
        {
            File.CreateSymbolicLink(Path.Combine(PluginRoot, "skills", "review", "secret.md"), sentinel);
            Directory.CreateSymbolicLink(Path.Combine(PluginRoot, "skills", "linked"), Path.Combine(_corpus, ".cratis", "ai", "skills", "example"));
            _linksCreated = true;
        }
        catch (Exception error) when (error is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            // Link creation is not permitted on every host.
        }
    }

    void Because() => _result = Install();

    [Fact]
    void should_not_install_the_links()
    {
        Assert.SkipUnless(_linksCreated, "The host does not permit symbolic links.");
        File.Exists(Managed("skills/review/secret.md")).ShouldBeFalse();
        Directory.Exists(Managed("skills/linked")).ShouldBeFalse();
    }

    [Fact]
    void should_warn_about_the_link()
    {
        Assert.SkipUnless(_linksCreated, "The host does not permit symbolic links.");
        (_result.Warnings ?? []).ShouldContain(warning => warning.Contains("acme") && warning.Contains("secret.md"));
    }
}
