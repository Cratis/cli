// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSource.when_downloading;

public class and_a_commit_is_given : given.a_repository_with_pinnable_commits
{
    AiPluginReference _plugin;
    AiCorpus _checkout;

    void Establish() => _plugin = new("spec", new Uri(_repository).AbsoluteUri, _commit);

    void Because() => _checkout = AiPluginSource.Fetch(_root, _plugin);

    void Destroy() => _checkout.Dispose();

    [Fact] void should_pass_validation() => AiPluginReference.Validate([_plugin]);
    [Fact] void should_check_out_the_commit() => File.ReadAllText(Path.Combine(_checkout.Path, "corpus.txt")).ShouldEqual("pinned");
    [Fact] void should_be_at_the_requested_commit() => AiCorpusSynchronizer.Revision(_checkout.Path).ShouldEqual(_commit);

    [Fact]
    void should_use_a_private_plugin_checkout()
    {
        Path.GetDirectoryName(_checkout.Path).ShouldEqual(Path.TrimEndingDirectorySeparator(Path.GetTempPath()));
        Path.GetFileName(_checkout.Path).StartsWith("cratis-ai-plugin-", StringComparison.Ordinal).ShouldBeTrue();
        if (!OperatingSystem.IsWindows())
        {
            File.GetUnixFileMode(_checkout.Path).ShouldEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    void should_not_check_out_a_git_link_as_a_link()
    {
        var link = new FileInfo(Path.Combine(_checkout.Path, "skills", "review", "linked.md"));
        link.Exists.ShouldBeTrue();
        link.LinkTarget.ShouldBeNull();
    }
}
