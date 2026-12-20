// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.for_AiCorpusSource.when_downloading;

public class and_a_sha256_commit_is_given : given.a_temporary_root
{
    string _repository;
    string _commit;
    AiCorpus _checkout;

    void Establish()
    {
        var working = Directory.CreateDirectory(Path.Combine(_root, "working")).FullName;
        Git(working, "init", "--quiet", "--object-format=sha256");
        File.WriteAllText(Path.Combine(working, "corpus.txt"), "pinned");
        Git(working, "add", ".");
        Git(working, "commit", "--quiet", "-m", "pinned");
        _commit = Git(working, "rev-parse", "HEAD");
        _repository = Path.Combine(_root, "repository.git");
        Git(working, "clone", "--quiet", "--bare", ".", _repository);
    }

    void Because() => _checkout = AiPluginSource.Fetch(_root, new("spec", new Uri(_repository).AbsoluteUri, _commit));

    void Destroy() => _checkout.Dispose();

    [Fact] void should_check_out_the_commit() => File.ReadAllText(Path.Combine(_checkout.Path, "corpus.txt")).ShouldEqual("pinned");
    [Fact] void should_be_at_the_requested_commit() => AiCorpusSynchronizer.Revision(_checkout.Path).ShouldEqual(_commit);

    static string Git(string directory, params string[] arguments)
    {
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            ArgumentList = { "-c", "user.name=spec", "-c", "user.email=spec@example.invalid" }
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd().Trim();
        process.WaitForExit();
        process.ExitCode.ShouldEqual(0);
        return output;
    }
}
