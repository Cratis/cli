// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_the_corpus_ships_the_opencode_plugin : Specification
{
    const string OtherPlugin = "export const Plugin = async () => ({});";
    string _project = null!;
    string _corpus = null!;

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
        var hooks = Path.Combine(_project, ".opencode", "plugins");
        Directory.CreateDirectory(hooks);
        File.WriteAllText(Path.Combine(hooks, "other.js"), OtherPlugin);
    }

    void Because() => AiCorpusSynchronizer.Synchronize(_project, _corpus, new(["opencode"], ["cratis/example"], ["csharp"]));

    [Fact] void should_link_the_opencode_plugin_at_the_corpus_adapter() => new FileInfo(Path.Combine(_project, ".opencode", "plugins", "cratis-ai.js")).LinkTarget.ShouldEqual("../../.cratis/ai/harnesses/opencode/plugins/cratis-ai.js");
    [Fact] void should_install_the_adapter() => File.Exists(Path.Combine(_project, ".cratis", "ai", "harnesses", "opencode", "plugins", "cratis-ai.js")).ShouldBeTrue();
    [Fact] void should_record_the_link() => JsonSerializer.Deserialize<AiInstallationManifest>(File.ReadAllText(Path.Combine(_project, ".cratis", "ai.manifest.json")))!.Integrations!.ShouldContain(link => link.Path == ".opencode/plugins/cratis-ai.js");
    [Fact] void should_report_no_drift_afterwards() => AiCorpusSynchronizer.Status(_project).ModifiedFiles.ShouldBeEmpty();

    [Fact] void should_keep_other_repository_plugins() => File.ReadAllText(Path.Combine(_project, ".opencode", "plugins", "other.js")).ShouldEqual(OtherPlugin);

    void Destroy()
    {
        if (Directory.Exists(_project)) Directory.Delete(_project, true);
        if (Directory.Exists(_corpus)) Directory.Delete(_corpus, true);
    }
}
