// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text.Json;

namespace Cratis.Cli.for_AiCorpusSynchronizer.given;

public class a_corpus_and_a_tagged_git_plugin : a_corpus_and_a_local_plugin
{
    protected const string FirstSkill = "# Review v1";
    protected const string SecondSkill = "# Review v2";
    protected string _firstCommit;
    protected string _secondCommit;
    string _working;
    string _repository;

    protected virtual string Ref => "v1";
    protected AiInstalledPlugin RecordedPlugin => JsonSerializer.Deserialize<AiInstallationManifest>(File.ReadAllText(ManifestPath))!.Plugins![0];
    protected string RecordedRevision => RecordedPlugin.Revision;
    protected string Refusal => $"Plugin 'acme' tag 'v1' now points to {_secondCommit} instead of the installed {_firstCommit}. Run the command again with `--accept-moved-tags` to take the new content, or pin `ref` to a commit.";
    string SkillPath => Path.Combine(_working, "skills", "review", "SKILL.md");

    void Establish()
    {
        _working = Directory.CreateDirectory(Path.Combine(_corpus, "working")).FullName;
        Git(_working, "init", "--quiet", "--initial-branch=main");
        Write(SkillPath, FirstSkill);
        Git(_working, "add", ".");
        Git(_working, "commit", "--quiet", "-m", "first skill");
        _firstCommit = Git(_working, "rev-parse", "HEAD");
        Git(_working, "tag", "-a", "-m", "v1", "v1");
        Git(_working, "branch", "release");
        _repository = Path.Combine(_corpus, "plugin.git");
        Git(_working, "clone", "--quiet", "--bare", ".", _repository);
        var source = new Uri(_repository).AbsoluteUri;
        WriteConfiguration($$"""[{"name":"acme","source":"{{source}}","ref":"{{Ref}}"}]""");
        InstallInitialPlugin();
    }

    protected virtual void InstallInitialPlugin() => Install().Conflicts.ShouldBeEmpty();

    protected void MoveTag()
    {
        CommitSecondSkill();
        Git(_working, "tag", "-f", "-a", "-m", "v1", "v1");
        Git(_working, "push", "--force", "--quiet", _repository, "refs/tags/v1");
    }

    protected void ReplaceTagWithBranch()
    {
        CommitSecondSkill();
        Git(_working, "branch", Ref);
        Git(_working, "push", "--quiet", _repository, $":refs/tags/{Ref}", $"refs/heads/{Ref}");
    }

    protected void InitializeProjectRepository() => Git(_project, "init", "--quiet");

    protected void AdvanceBranch()
    {
        Git(_working, "checkout", "--quiet", "release");
        CommitSecondSkill();
        Git(_working, "push", "--quiet", _repository, "refs/heads/release");
    }

    protected (string Path, string Kind, string Content)[] Snapshot() =>
        [.. SnapshotTree(new(_project)).OrderBy(entry => entry.Path, StringComparer.Ordinal)];

    protected async Task<int> RunUpdate(params string[] options)
    {
        var previousDirectory = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(_project);
            return await CliApp.Create().RunAsync(["ai", "update", "--source", _corpus, "-o", "json", .. options], TestContext.Current.CancellationToken);
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
        }
    }

    void CommitSecondSkill()
    {
        Write(SkillPath, SecondSkill);
        Git(_working, "commit", "--quiet", "-am", "second skill");
        _secondCommit = Git(_working, "rev-parse", "HEAD");
    }

    static IEnumerable<(string Path, string Kind, string Content)> SnapshotTree(DirectoryInfo directory)
    {
        foreach (var entry in directory.EnumerateFileSystemInfos())
        {
            if (entry.LinkTarget is { } target)
            {
                yield return (entry.FullName, "link", target);
            }
            else if (entry is DirectoryInfo subdirectory)
            {
                yield return (entry.FullName, "directory", string.Empty);
                foreach (var child in SnapshotTree(subdirectory)) yield return child;
            }
            else
            {
                yield return (entry.FullName, "file", Convert.ToBase64String(File.ReadAllBytes(entry.FullName)));
            }
        }
    }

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
