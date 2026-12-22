// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_the_repository_owns_the_opencode_plugin : Specification
{
    const string RepositoryPlugin = "export const Mine = async () => ({});";
    string _project = null!;
    string _corpus = null!;
    string _plugin = null!;
    SyncResult _result = null!;

    void Establish()
    {
        _project = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        _corpus = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        var root = Path.Combine(_corpus, ".cratis", "ai");
        Directory.CreateDirectory(Path.Combine(root, "rules"));
        Directory.CreateDirectory(Path.Combine(root, "harnesses", "opencode", "plugins"));
        File.WriteAllText(Path.Combine(root, "manifest.json"), """{"harnesses":["opencode"],"profiles":["cratis/example"],"languages":["csharp"]}""");
        File.WriteAllText(Path.Combine(root, "profile-catalog.json"), """{"publicProfiles":[{"id":"cratis/example","availableTargets":["example"]}],"engineeringProfiles":[]}""");
        File.WriteAllText(Path.Combine(root, "rules", "general.md"), "# Rule");
        File.WriteAllText(Path.Combine(root, "harnesses", "opencode", "plugins", "cratis-ai.js"), "export const Plugin = async () => ({});");
        Directory.CreateDirectory(Path.Combine(_project, ".opencode", "plugins"));
        _plugin = Path.Combine(_project, ".opencode", "plugins", "cratis-ai.js");
        File.WriteAllText(_plugin, RepositoryPlugin);
    }

    void Because() => _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, new(["opencode"], ["cratis/example"], ["csharp"]));

    [Fact]
    void should_keep_the_repository_file()
    {
        File.ReadAllText(_plugin).ShouldEqual(RepositoryPlugin);
        new FileInfo(_plugin).LinkTarget.ShouldBeNull();
    }

    [Fact] void should_not_report_a_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_warn_that_the_guards_are_not_active() => (_result.Warnings ?? []).Count(warning => warning.Contains("'.opencode/plugins/cratis-ai.js'", StringComparison.Ordinal) && warning.Contains("NOT active", StringComparison.Ordinal)).ShouldEqual(1);

    void Destroy()
    {
        if (Directory.Exists(_project)) Directory.Delete(_project, true);
        if (Directory.Exists(_corpus)) Directory.Delete(_corpus, true);
    }
}
