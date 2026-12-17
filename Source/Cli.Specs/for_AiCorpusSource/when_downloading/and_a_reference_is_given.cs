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
        Git(working, "add", ".");
        Git(working, "commit", "--quiet", "-m", "tagged");
        Git(working, "tag", "v1");
        File.WriteAllText(file, "current");
        Git(working, "commit", "--quiet", "-am", "current");
        _repository = Path.Combine(_root, "repository.git");
        Git(working, "clone", "--quiet", "--bare", ".", _repository);
    }

    void Because() => _destination = AiCorpusSource.Download(new Uri(_repository).AbsoluteUri, Path.Combine(_root, "clones"), "v1");

    [Fact] void should_check_out_the_reference() => File.ReadAllText(Path.Combine(_destination, "corpus.txt")).ShouldEqual("tagged");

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
