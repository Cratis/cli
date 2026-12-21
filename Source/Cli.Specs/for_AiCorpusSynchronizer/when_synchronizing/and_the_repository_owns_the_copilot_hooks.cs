// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_the_repository_owns_the_copilot_hooks : Specification
{
    const string RepositoryHooks = """{"version":1, "hooks":{}}""";
    string _project = null!;
    string _corpus = null!;
    string _hooks = null!;
    SyncResult _result = null!;

    void Establish()
    {
        _project = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        _corpus = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        var root = Path.Combine(_corpus, ".cratis", "ai");
        Directory.CreateDirectory(Path.Combine(root, "rules"));
        Directory.CreateDirectory(Path.Combine(root, "harnesses", "copilot"));
        File.WriteAllText(Path.Combine(root, "manifest.json"), """{"harnesses":["copilot"],"profiles":["cratis/example"],"languages":["csharp"]}""");
        File.WriteAllText(Path.Combine(root, "profile-catalog.json"), """{"publicProfiles":[{"id":"cratis/example","availableTargets":["example"]}],"engineeringProfiles":[]}""");
        File.WriteAllText(Path.Combine(root, "rules", "general.md"), "# Rule");
        File.WriteAllText(Path.Combine(root, "harnesses", "copilot", "hooks.json"), """{"version":1,"hooks":{}}""");
        Directory.CreateDirectory(Path.Combine(_project, ".github", "hooks"));
        _hooks = Path.Combine(_project, ".github", "hooks", "cratis-ai.json");
        File.WriteAllText(_hooks, RepositoryHooks);
    }

    void Because() => _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, new(["copilot"], ["cratis/example"], ["csharp"]));

    [Fact]
    void should_keep_the_repository_file()
    {
        File.ReadAllText(_hooks).ShouldEqual(RepositoryHooks);
        new FileInfo(_hooks).LinkTarget.ShouldBeNull();
    }

    [Fact] void should_not_report_a_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_warn_that_the_guards_are_not_active() => (_result.Warnings ?? []).Count(warning => warning.Contains("'.github/hooks/cratis-ai.json'", StringComparison.Ordinal) && warning.Contains("NOT active", StringComparison.Ordinal)).ShouldEqual(1);

    void Destroy()
    {
        if (Directory.Exists(_project)) Directory.Delete(_project, true);
        if (Directory.Exists(_corpus)) Directory.Delete(_corpus, true);
    }
}
