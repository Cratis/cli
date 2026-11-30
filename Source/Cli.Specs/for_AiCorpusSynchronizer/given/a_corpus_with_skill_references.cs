// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.given;

public class a_corpus_with_skill_references : Specification
{
    protected const string Neutral = "goals.md,overview.md";
    protected const string Everything = "csharp-testing.md,csharp.md,goals.md,kotlin-coroutines.md,overview.md,python.md,typescript.md";

    protected string _project = null!;
    protected string _corpus = null!;

    void Establish()
    {
        _project = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        _corpus = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        var managed = Path.Combine(_corpus, ".cratis", "ai");
        var references = Path.Combine(managed, "skills", "example-skill", "references");
        Directory.CreateDirectory(references);
        File.WriteAllText(Path.Combine(managed, "manifest.json"), "{\"harnesses\":[],\"profiles\":[\"cratis/example\"],\"languages\":[\"csharp\",\"typescript\",\"kotlin\",\"python\",\"go\",\"react\"]}");
        File.WriteAllText(Path.Combine(managed, "profile-catalog.json"), "{\"publicProfiles\":[{\"id\":\"cratis/example\",\"availableTargets\":[\"example-skill\"]}],\"engineeringProfiles\":[]}");
        File.WriteAllText(Path.Combine(managed, "skills", "example-skill", "SKILL.md"), "# Skill");
        foreach (var name in Everything.Split(',')) File.WriteAllText(Path.Combine(references, name), "# Reference");
    }

    protected SyncResult Synchronize(params string[] languages) => AiCorpusSynchronizer.Synchronize(_project, _corpus, new([], ["cratis/example"], languages));

    protected string InstalledReferences() => string.Join(
        ',',
        Directory.EnumerateFiles(Path.Combine(_project, ".cratis", "ai", "skills", "example-skill", "references")).Select(Path.GetFileName).Order(StringComparer.Ordinal));

    void Destroy()
    {
        if (Directory.Exists(_project)) Directory.Delete(_project, true);
        Directory.Delete(_corpus, true);
    }
}
