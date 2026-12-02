// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_the_project_is_a_git_repository : given.a_corpus_with_profile_scoped_rules
{
    const string RootIgnore = "bin/\n";

    void Establish()
    {
        Directory.CreateDirectory(_project);
        Git("init", "--quiet");
        File.WriteAllText(Path.Combine(_project, ".gitignore"), RootIgnore);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("\uFEFFscratch/\r\nother/")]
    void should_keep_the_journal_lock_ignored_without_duplicating_the_rule(string? existing)
    {
        var directory = Path.Combine(_project, ".cratis");
        var ignore = Path.Combine(directory, ".gitignore");
        if (existing is not null)
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(ignore, existing);
        }

        var expected = Encoding.UTF8.GetBytes(existing is null ? "ai.journal.lock\n" : $"{existing}\nai.journal.lock\n");
        var configuration = new AiConfiguration([], ["cratis/example"], []);
        AiCorpusSynchronizer.Synchronize(_project, _corpus, configuration).Conflicts.ShouldBeEmpty();
        File.ReadAllBytes(ignore).ShouldEqual(expected);
        Git("check-ignore", "--quiet", "--", ".cratis/ai.journal.lock");

        AiCorpusSynchronizer.Synchronize(_project, _corpus, configuration).Conflicts.ShouldBeEmpty();
        File.ReadAllBytes(ignore).ShouldEqual(expected);

        AiCorpusSynchronizer.Uninstall(_project).Conflicts.ShouldBeEmpty();
        File.ReadAllBytes(ignore).ShouldEqual(expected);
        File.Exists(Path.Combine(directory, "ai.journal.lock")).ShouldBeTrue();
        File.ReadAllText(Path.Combine(_project, ".gitignore")).ShouldEqual(RootIgnore);
    }

    void Git(params string[] arguments)
    {
        var start = new ProcessStartInfo("git", arguments) { WorkingDirectory = _project, UseShellExecute = false };
        using var process = Process.Start(start)!;
        process.WaitForExit(10_000).ShouldBeTrue();
        process.ExitCode.ShouldEqual(0);
    }
}
