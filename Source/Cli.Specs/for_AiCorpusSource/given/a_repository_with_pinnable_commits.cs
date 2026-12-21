// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.for_AiCorpusSource.given;

/// <summary>A bare repository with commit A (tagged with an annotated tag v1) followed by commit B.</summary>
public class a_repository_with_pinnable_commits : a_temporary_root
{
    protected string _repository;
    protected string _commit;
    protected string _tagObject;

    void Establish()
    {
        var working = Directory.CreateDirectory(Path.Combine(_root, "working")).FullName;
        var file = Path.Combine(working, "corpus.txt");
        Git(working, "init", "--quiet");
        File.WriteAllText(file, "pinned");
        var skill = Directory.CreateDirectory(Path.Combine(working, "skills", "review")).FullName;
        File.WriteAllText(Path.Combine(skill, "SKILL.md"), "# Review");
        Git(working, "add", ".");
        File.WriteAllText(Path.Combine(working, "link-target"), "../../corpus.txt");
        var objectId = Git(working, "hash-object", "-w", "link-target");

        // Write a Git symlink entry without requiring the host to permit symlink creation.
        Git(working, "update-index", "--add", "--cacheinfo", $"120000,{objectId},skills/review/linked.md");
        Git(working, "commit", "--quiet", "-m", "pinned");
        _commit = Git(working, "rev-parse", "HEAD");
        Git(working, "tag", "-a", "-m", "v1", "v1");
        _tagObject = Git(working, "rev-parse", "v1");
        File.WriteAllText(file, "current");
        Git(working, "commit", "--quiet", "-m", "current", "--", "corpus.txt");
        _repository = Path.Combine(_root, "repository.git");
        Git(working, "clone", "--quiet", "--bare", ".", _repository);
    }

    protected static string Git(string directory, params string[] arguments)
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
