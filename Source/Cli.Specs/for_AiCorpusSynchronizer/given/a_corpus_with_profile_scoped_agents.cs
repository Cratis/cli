// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.given;

public class a_corpus_with_profile_scoped_agents : Specification
{
    protected static readonly string[] Harnesses = ["claude", "copilot", "pi", "opencode"];
    protected string _project = null!;
    protected string _corpus = null!;
    protected SyncResult _result = null!;

    protected string Canonical => Path.Combine(_project, ".cratis", "ai", "agents");

    void Establish()
    {
        _project = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        _corpus = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        var root = Path.Combine(_corpus, ".cratis", "ai");
        Directory.CreateDirectory(Path.Combine(root, "rules"));
        File.WriteAllText(Path.Combine(root, "rules", "general.md"), "---\napplyTo: \"**/*\"\n---\n# General");
        File.WriteAllText(Path.Combine(root, "manifest.json"), "{\"harnesses\":[\"claude\",\"copilot\",\"pi\",\"opencode\"],\"profiles\":[\"none\",\"alpha\",\"beta\",\"all\",\"bundle\",\"strict\",\"ghost\",\"loose\"],\"languages\":[]}");
        File.WriteAllText(
            Path.Combine(root, "profile-catalog.json"),
            "{\"publicProfiles\":[{\"id\":\"none\",\"agents\":[]},{\"id\":\"alpha\",\"agents\":[\"alpha\"]},{\"id\":\"beta\",\"agents\":[\"beta\"]},{\"id\":\"all\"},{\"id\":\"bundle\",\"composes\":[\"alpha\"]},{\"id\":\"strict\",\"composes\":[\"alpha\"],\"agents\":[\"beta\"]},{\"id\":\"ghost\",\"agents\":[\"ghost\",\"alpha\"]},{\"id\":\"loose\",\"agents\":\"alpha\"}],\"engineeringProfiles\":[]}");
        foreach (var folder in new[] { "agents", "harnesses/pi/agents", "harnesses/opencode/agents" })
        {
            Directory.CreateDirectory(Path.Combine(root, folder));
            foreach (var stem in new[] { "alpha", "beta" }) File.WriteAllText(Path.Combine(root, folder, $"{stem}.md"), $"# {stem} in {folder}");
        }
    }

    protected SyncResult Sync(params string[] profiles) => AiCorpusSynchronizer.Synchronize(_project, _corpus, new(Harnesses, profiles, []));

    protected string[] Stems(string relativeFolder)
    {
        var folder = Path.Combine(_project, relativeFolder.Replace('/', Path.DirectorySeparatorChar));
        return Directory.Exists(folder) ? [.. Directory.EnumerateFiles(folder).Select(file => Path.GetFileName(file).Split('.')[0]).Order(StringComparer.Ordinal)] : [];
    }

    protected bool Occupied(string path) => AiCorpusSynchronizer.PathExists(Path.Combine(_project, path));

    void Destroy()
    {
        if (Directory.Exists(_project)) Directory.Delete(_project, true);
        Directory.Delete(_corpus, true);
    }
}
