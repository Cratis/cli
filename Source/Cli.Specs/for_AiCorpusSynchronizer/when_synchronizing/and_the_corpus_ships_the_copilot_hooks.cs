// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_the_corpus_ships_the_copilot_hooks : Specification
{
    const string OtherHooks = """{"version":1,"hooks":{}}""";
    string _project = null!;
    string _corpus = null!;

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
        var hooks = Path.Combine(_project, ".github", "hooks");
        Directory.CreateDirectory(hooks);
        File.WriteAllText(Path.Combine(hooks, "other.json"), OtherHooks);
    }

    void Because() => AiCorpusSynchronizer.Synchronize(_project, _corpus, new(["copilot"], ["cratis/example"], ["csharp"]));

    [Fact] void should_link_the_copilot_hooks_at_the_corpus_adapter() => new FileInfo(Path.Combine(_project, ".github", "hooks", "cratis-ai.json")).LinkTarget.ShouldEqual("../../.cratis/ai/harnesses/copilot/hooks.json");
    [Fact] void should_install_the_adapter() => File.Exists(Path.Combine(_project, ".cratis", "ai", "harnesses", "copilot", "hooks.json")).ShouldBeTrue();
    [Fact] void should_record_the_link() => JsonSerializer.Deserialize<AiInstallationManifest>(File.ReadAllText(Path.Combine(_project, ".cratis", "ai.manifest.json")))!.Integrations!.ShouldContain(link => link.Path == ".github/hooks/cratis-ai.json");
    [Fact] void should_report_no_drift_afterwards() => AiCorpusSynchronizer.Status(_project).ModifiedFiles.ShouldBeEmpty();

    [Fact]
    void should_install_the_copilot_hooks_without_a_managed_marker()
    {
        using var hooks = JsonDocument.Parse(File.ReadAllText(Path.Combine(_project, ".cratis", "ai", "harnesses", "copilot", "hooks.json")));
        hooks.RootElement.TryGetProperty("$cratisAiManaged", out _).ShouldBeFalse();
    }

    [Fact] void should_keep_other_repository_hooks() => File.ReadAllText(Path.Combine(_project, ".github", "hooks", "other.json")).ShouldEqual(OtherHooks);

    void Destroy()
    {
        if (Directory.Exists(_project)) Directory.Delete(_project, true);
        if (Directory.Exists(_corpus)) Directory.Delete(_corpus, true);
    }
}
