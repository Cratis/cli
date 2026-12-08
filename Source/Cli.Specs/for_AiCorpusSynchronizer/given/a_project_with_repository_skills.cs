// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.given;

public class a_project_with_repository_skills : a_corpus_for_all_harnesses
{
    protected const string OwnSkill = "---\nname: local\ndescription: Repository skill\n---\n# Repository";
    protected static readonly string[] _otherHarnessSkills = [".claude/skills", ".github/skills", ".pi/skills", ".cursor/skills", ".opencode/skills"];

    protected string ManifestFile => Path.Combine(_project, ".cratis", "ai.manifest.json");

    void Establish()
    {
        foreach (var name in new[] { "example", "review" })
        {
            var skill = Path.Combine(_corpus, ".cratis", "ai", "skills", name);
            Directory.CreateDirectory(skill);
            File.WriteAllText(Path.Combine(skill, "SKILL.md"), $"---\nname: {name}\ndescription: Managed\n---\n# Skill");
        }
        var catalog = Path.Combine(_corpus, ".cratis", "ai", "profile-catalog.json");
        File.WriteAllText(catalog, File.ReadAllText(catalog).Replace("{\"id\":\"cratis/example\"}", "{\"id\":\"cratis/example\",\"availableTargets\":[\"example\",\"review\"]}"));
    }

    protected string Absolute(string relative) => Path.Combine(_project, relative);

    protected string? LinkTarget(string relative) => new FileInfo(Absolute(relative)).LinkTarget;

    protected string ReadOwn(string folder) => File.ReadAllText(Path.Combine(Absolute(folder), "SKILL.md"));

    protected void WriteRepositorySkill(string folder, string name, string content)
    {
        var skill = Path.Combine(Absolute(folder), name);
        Directory.CreateDirectory(skill);
        File.WriteAllText(Path.Combine(skill, "SKILL.md"), content);
    }

    protected SyncResult InstallAll(bool force = false, bool dryRun = false) => AiCorpusSynchronizer.Synchronize(_project, _corpus, AllHarnesses, force, dryRun);

    protected void ReplaceSharedLinkWithFolder()
    {
        Directory.Delete(Absolute(".agents/skills"));
        WriteRepositorySkill(".agents/skills", "local", OwnSkill);
    }

    /// <summary>Synchronizes until the first link written to a path with the given ending once the journal exists, where the process is taken to have died.</summary>
    /// <param name="pathEnding">The end of the path whose link is never written.</param>
    protected void InterruptAtLink(string pathEnding) => InterruptAt("link", pathEnding);

    /// <summary>Synchronizes until the first operation of the given kind on a path with the given ending once the journal exists, where the process is taken to have died.</summary>
    /// <param name="kind">The kind of operation that is never performed.</param>
    /// <param name="pathEnding">The end of the path the operation targets.</param>
    protected void InterruptAt(string kind, string pathEnding)
    {
        var journal = Absolute(".cratis/ai.journal.json");
        var operations = new AiFileOperations(false)
        {
            ObserveDestination = (operation, path) =>
            {
                if (operation == kind && File.Exists(journal) && path.EndsWith(pathEnding, StringComparison.Ordinal)) throw new IOException("Interrupted.");
            }
        };
        Catch.Exception(() => AiCorpusSynchronizer.Synchronize(_project, _corpus, AllHarnesses, new AiCorpusExecution(false, operations))).ShouldBeOfExactType<IOException>();
    }
}
