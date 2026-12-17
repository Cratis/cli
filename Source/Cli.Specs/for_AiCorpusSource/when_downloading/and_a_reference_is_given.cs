// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.for_AiCorpusSource.when_downloading;

public class and_a_reference_is_given : given.a_temporary_root
{
    string _repository;
    string _destination;

    void Establish()
    {
        var working = Directory.CreateDirectory(Path.Combine(_root, "working")).FullName;
        var file = Path.Combine(working, "corpus.txt");
        Git(working, "init", "--quiet");
        File.WriteAllText(file, "tagged");
        var skill = Directory.CreateDirectory(Path.Combine(working, "skills", "review")).FullName;
        File.WriteAllText(Path.Combine(skill, "SKILL.md"), "# Review");
        Git(working, "add", ".");
        var target = Path.Combine(working, "link-target");
        File.WriteAllText(target, "../../corpus.txt");
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = working,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            ArgumentList = { "hash-object", "-w", "link-target" }
        };
        using var hash = Process.Start(start)!;
        var objectId = hash.StandardOutput.ReadToEnd().Trim();
        hash.WaitForExit();
        hash.ExitCode.ShouldEqual(0);

        // Write a Git symlink entry without requiring the host to permit symlink creation.
        Git(working, "update-index", "--add", "--cacheinfo", $"120000,{objectId},skills/review/linked.md");
        Git(working, "commit", "--quiet", "-m", "tagged");
        Git(working, "tag", "v1");
        File.WriteAllText(file, "current");
        Git(working, "commit", "--quiet", "-m", "current", "--", "corpus.txt");
        _repository = Path.Combine(_root, "repository.git");
        Git(working, "clone", "--quiet", "--bare", ".", _repository);
    }

    void Because() => _destination = AiCorpusSource.Download(new Uri(_repository).AbsoluteUri, "v1", plugin: false);

    void Destroy() => new AiCorpus(_destination, true).Dispose();

    [Fact] void should_use_a_private_corpus_checkout() => AssertPrivateCheckout(_destination, "cratis-ai-corpus-");
    [Fact] void should_check_out_the_reference() => File.ReadAllText(Path.Combine(_destination, "corpus.txt")).ShouldEqual("tagged");

    [Fact]
    void should_use_private_disposable_folders_for_plugin_checkouts()
    {
        var plugin = new AiPluginReference("spec", new Uri(_repository).AbsoluteUri, "v1");
        string path;
        using (var first = AiPluginSource.Fetch(_root, plugin))
        using (var second = AiPluginSource.Fetch(_root, plugin))
        {
            path = first.Path;
            AssertPrivateCheckout(first.Path, "cratis-ai-plugin-");
            AssertPrivateCheckout(second.Path, "cratis-ai-plugin-");
            first.Path.ShouldNotEqual(second.Path);
        }
        Directory.Exists(path).ShouldBeFalse();
    }

    [Fact]
    void should_not_vendor_a_git_link_blob()
    {
        var plugin = new AiPluginReference("spec", new Uri(_repository).AbsoluteUri, "v1");
        using var checkout = AiPluginSource.Fetch(_root, plugin);
        var link = new FileInfo(Path.Combine(checkout.Path, "skills", "review", "linked.md"));
        link.Exists.ShouldBeTrue();
        link.LinkTarget.ShouldBeNull();

        var selection = AiPluginResolver.Resolve(_root, [(plugin, checkout)], []);

        Assert.Single(selection.Assets).Destination.ShouldEqual("skills/review/SKILL.md");
    }

    static void AssertPrivateCheckout(string path, string prefix)
    {
        Path.GetDirectoryName(path).ShouldEqual(Path.TrimEndingDirectorySeparator(Path.GetTempPath()));
        Path.GetFileName(path).StartsWith(prefix, StringComparison.Ordinal).ShouldBeTrue();
        if (!OperatingSystem.IsWindows())
        {
            File.GetUnixFileMode(path).ShouldEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    static void Git(string directory, params string[] arguments)
    {
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            ArgumentList = { "-c", "user.name=spec", "-c", "user.email=spec@example.invalid" }
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        process.WaitForExit();
        process.ExitCode.ShouldEqual(0);
    }
}
