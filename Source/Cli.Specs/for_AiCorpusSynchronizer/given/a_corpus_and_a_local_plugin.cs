// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.given;

public class a_corpus_and_a_local_plugin : a_corpus_with_profile_scoped_rules
{
    protected const string LocalPlugins = """[{"name":"acme","source":"./tools/acme"}]""";
    protected const string CorpusSkill = "# Corpus example";

    protected string PluginRoot => Path.Combine(_project, "tools", "acme");
    protected string Cratis => Path.Combine(_project, ".cratis");
    protected string ConfigurationPath => Path.Combine(Cratis, "ai.json");
    protected string ManifestPath => Path.Combine(Cratis, "ai.manifest.json");
    protected string ManagedReview => Managed("skills/review/SKILL.md");
    protected static AiConfiguration Selection => new(["claude", "pi"], ["cratis/example"], []);

    void Establish()
    {
        Write(Path.Combine(_corpus, ".cratis", "ai", "manifest.json"), """{"harnesses":["claude","pi"],"profiles":["cratis/example"],"languages":[]}""");
        Write(Path.Combine(_corpus, ".cratis", "ai", "skills", "example", "SKILL.md"), CorpusSkill);
        Write(Path.Combine(_corpus, ".cratis", "ai", "profile-catalog.json"), """{"publicProfiles":[{"id":"cratis/example","availableTargets":["example"]}],"engineeringProfiles":[]}""");
        Write(Path.Combine(PluginRoot, "skills", "review", "SKILL.md"), "# Plugin review");
        Write(Path.Combine(PluginRoot, "skills", "review", "references", "guide.md"), "# Review guide");
        WriteConfiguration();
    }

    protected void WriteConfiguration(string? plugins = LocalPlugins) => Write(ConfigurationPath,
        """{"harnesses":["claude","pi"],"profiles":["cratis/example"],"languages":[]""" +
        (plugins is null ? string.Empty : $",\"plugins\":{plugins}") + "}");

    protected string Managed(string relative) => Path.Combine(Cratis, "ai", relative);

    protected SyncResult Install() => AiCorpusSynchronizer.Synchronize(_project, _corpus, Selection);

    protected SyncResult Update() => AiCorpusSynchronizer.Synchronize(_project, _corpus, AiCorpusSynchronizer.Status(_project).Configuration);

    protected static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
