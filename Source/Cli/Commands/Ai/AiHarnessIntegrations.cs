// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>Plans, creates, removes, and checks the harness links Cratis owns in a project.</summary>
static class AiHarnessIntegrations
{
    internal const string CodexHooksPath = ".codex/hooks.json";
    internal const string CopilotHooksPath = ".github/hooks/cratis-ai.json";
    internal const string CursorHooksPath = ".cursor/hooks.json";
    internal const string OpenCodePluginPath = ".opencode/plugins/cratis-ai.js";

    /// <summary>
    /// Producer conditionals have emitted both layouts. Before 3.1.3, nested Claude
    /// instructions also used PreserveExisting=false. These are exact historical pairs,
    /// not a target-prefix exemption; filesystem ownership is still checked separately.
    /// </summary>
    static readonly AiManagedIntegration[] _historicalProducerPairs =
    [
        new(".pi/agents", "../.cratis/ai/agents", true),
        new(".pi/agents", "../.cratis/ai/harnesses/pi/agents", true),
        new(".opencode/agents", "../.cratis/ai/agents", true),
        new(".opencode/agents", "../.cratis/ai/harnesses/opencode/agents", true),
        new(".github/instructions", "../.cratis/ai/rules", true),
        new(".github/instructions", "../.cratis/ai/harnesses/copilot/instructions", true),
        new(".claude/CLAUDE.md", "../.cratis/ai/rules/general.md", false),
        new(".claude/CLAUDE.md", "../.cratis/ai/rules/project.md", false)
    ];

    static readonly (string Harness, Action<Planner> Plan)[] _harnessPlans =
    [
        ("claude", PlanClaude),
        ("codex", PlanCodex),
        ("copilot", PlanCopilot),
        ("pi", PlanPi),
        ("cursor", PlanCursor),
        ("opencode", PlanOpenCode)
    ];

    /// <summary>Plans the links the selected harnesses get into the corpus.</summary>
    /// <param name="harnesses">The selected harnesses.</param>
    /// <param name="files">The corpus files, relative to the managed root.</param>
    /// <param name="hasProjectInstructions">Whether the project has its own instructions.</param>
    /// <param name="includeAbsentTargets">
    /// Whether to plan a link whose target the corpus does not carry. Earlier producers linked unconditionally, so
    /// reading what they recorded needs it; a new installation must not, or it leaves links that lead nowhere.
    /// </param>
    /// <param name="skills">The repository-owned skills folders; null plans every skills path as a link into the corpus.</param>
    /// <returns>The planned links, by path.</returns>
    internal static Dictionary<string, AiManagedIntegration> Plan(IEnumerable<string> harnesses, IEnumerable<string> files, bool hasProjectInstructions, bool includeAbsentTargets = false, AiSkillLayout? skills = null)
    {
        var selected = harnesses.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var planner = new Planner([.. files], hasProjectInstructions, includeAbsentTargets, skills ?? AiSkillLayout.None);
        foreach (var (harness, plan) in _harnessPlans)
        {
            if (selected.Contains(harness)) plan(planner);
        }
        return planner.Plans;
    }

    internal static HashSet<AiManagedIntegration> Registry(IEnumerable<string> files)
    {
        var harnesses = _harnessPlans.Select(harness => harness.Harness).ToArray();
        var registry = new HashSet<AiManagedIntegration>(Plan(harnesses, files, false, includeAbsentTargets: true).Values);
        registry.UnionWith(Plan(harnesses, files, true, includeAbsentTargets: true).Values);
        foreach (var skills in new[] { AiSkillLayout.All, AiSkillLayout.Shared })
        {
            registry.UnionWith(Plan(harnesses, files, false, includeAbsentTargets: true, skills).Values);
            registry.UnionWith(Plan(harnesses, files, true, includeAbsentTargets: true, skills).Values);
        }
        registry.UnionWith(_historicalProducerPairs);

        // Manifests sort files, losing the producer's original first-entry order for duplicate basenames.
        // Every candidate still has to be generated from a canonical recorded corpus file by the producer.
        foreach (var file in files)
        {
            registry.UnionWith(Plan(harnesses, [file], false).Values.Where(integration => integration.Target == $"../../.cratis/ai/{file}"));
        }
        return registry;
    }

    internal static bool IsSkillsPath(string path) => AiSkillLayout.SkillsPaths.Contains(path, StringComparer.Ordinal);

    /// <summary>Checks whether an integration is a skills link the CLI creates: a whole-folder link or a per-skill link.</summary>
    /// <param name="integration">The integration to check.</param>
    /// <returns>True when the path and target match what the CLI plans for skills.</returns>
    internal static bool IsSkillIntegration(AiManagedIntegration integration)
    {
        if (IsSkillsPath(integration.Path)) return string.Equals(integration.Target, "../.cratis/ai/skills", StringComparison.Ordinal) || string.Equals(integration.Target, "../.agents/skills", StringComparison.Ordinal);
        var separator = integration.Path.LastIndexOf('/');
        if (separator < 0) return false;
        var name = integration.Path[(separator + 1)..];
        return IsSkillsPath(integration.Path[..separator]) && name.Length > 0 && integration.Target == $"../../.cratis/ai/skills/{name}";
    }

    internal static void Create(AiOwnershipPlan ownership, AiManagedIntegration integration, AiFileOperations operations)
    {
        var path = ownership.IntegrationPath(integration);
        operations.CreateDirectoryFor(path);
        operations.CreateSymbolicLink(path, integration.Target, integration.IsDirectory);
    }

    internal static bool Delete(AiOwnershipPlan ownership, AiManagedIntegration integration, AiFileOperations operations)
    {
        var path = ownership.IntegrationPath(integration);
        if (!AiCorpusSynchronizer.PathExists(path)) return false;
        if (File.GetAttributes(path).HasFlag(FileAttributes.Directory)) operations.DeleteDirectory(path);
        else operations.DeleteFile(path);
        return true;
    }

    static void PlanClaude(Planner planner)
    {
        planner.Add("CLAUDE.md", planner.RootInstructionsTarget, false, preserveExisting: true);
        planner.Add(".claude/CLAUDE.md", planner.NestedInstructionsTarget, false, preserveExisting: true);
        planner.Add(".claude/agents", "../.cratis/ai/agents", true);
        planner.Add(".claude/hooks", "../.cratis/ai/hooks", true);
        planner.Add(".claude/prompts", "../.cratis/ai/prompts", true);
        planner.Add(".claude/rules", "../.cratis/ai/rules", true);
        planner.Add(".claude/settings.json", "../.cratis/ai/hooks/settings.template.json", false);
        planner.AddSkills(".claude/skills");
        planner.AddCommands(".claude/commands");
    }

    static void PlanCodex(Planner planner)
    {
        planner.AddRootInstructions();
        planner.AddSkills(".agents/skills");
        planner.AddShippedFile(CodexHooksPath, "../.cratis/ai/harnesses/codex/hooks.json", "harnesses/codex/hooks.json");
    }

    static void PlanCopilot(Planner planner)
    {
        planner.Add(".github/copilot-instructions.md", planner.NestedInstructionsTarget, false, preserveExisting: true);
        var hasCopilotInstructions = planner.Files.Any(file => file.StartsWith("harnesses/copilot/instructions/", StringComparison.Ordinal));
        planner.Add(".github/instructions", hasCopilotInstructions ? "../.cratis/ai/harnesses/copilot/instructions" : "../.cratis/ai/rules", true);
        planner.Add(".github/prompts", "../.cratis/ai/prompts", true);
        planner.AddSkills(".github/skills");
        planner.AddAgents(".github/agents", ".agent.md");
        planner.AddShippedFile(CopilotHooksPath, "../../.cratis/ai/harnesses/copilot/hooks.json", "harnesses/copilot/hooks.json");
    }

    static void PlanPi(Planner planner)
    {
        planner.AddRootInstructions();

        // The canonical agents declare Claude-style tool names (Read, Grep, Glob, ...). Pi agent loaders other than
        // Cratis' own do not translate them, so the corpus ships Pi-native adapters under harnesses/pi/agents. Link
        // those when the corpus carries them; an older corpus without them falls back to the canonical directory.
        var hasPiAgents = planner.Files.Any(file => file.StartsWith("harnesses/pi/agents/", StringComparison.Ordinal));
        planner.Add(".pi/agents", hasPiAgents ? "../.cratis/ai/harnesses/pi/agents" : "../.cratis/ai/agents", true);
        planner.Add(".pi/extensions", "../.cratis/ai/harnesses/pi/extensions", true);
        planner.AddSkills(".pi/skills");
        planner.AddCommands(".pi/prompts");
    }

    static void PlanCursor(Planner planner)
    {
        planner.Add(".cursor/agents", "../.cratis/ai/agents", true);
        planner.Add(".cursor/rules", "../.cratis/ai/harnesses/cursor/rules", true);
        planner.AddSkills(".cursor/skills");
        planner.AddCommands(".cursor/commands");
        planner.AddShippedFile(CursorHooksPath, "../.cratis/ai/harnesses/cursor/hooks.json", "harnesses/cursor/hooks.json");
    }

    static void PlanOpenCode(Planner planner)
    {
        planner.AddRootInstructions();

        // OpenCode cannot consume the canonical agent shape: it has no tools allowlist and restricts through a
        // permission map, so the corpus ships generated adapters under harnesses/opencode/agents. Link those when
        // the corpus carries them; an older corpus without them falls back to the canonical directory.
        var hasOpenCodeAgents = planner.Files.Any(file => file.StartsWith("harnesses/opencode/agents/", StringComparison.Ordinal));
        planner.Add(".opencode/agents", hasOpenCodeAgents ? "../.cratis/ai/harnesses/opencode/agents" : "../.cratis/ai/agents", true);
        planner.AddSkills(".opencode/skills");
        planner.AddCommands(".opencode/commands");
        planner.AddShippedFile(OpenCodePluginPath, "../../.cratis/ai/harnesses/opencode/plugins/cratis-ai.js", "harnesses/opencode/plugins/cratis-ai.js");
    }

    sealed class Planner(IReadOnlyCollection<string> files, bool hasProjectInstructions, bool includeAbsentTargets, AiSkillLayout skills)
    {
        const string ManagedPrefix = ".cratis/ai/";

        internal Dictionary<string, AiManagedIntegration> Plans { get; } = [with(StringComparer.Ordinal)];

        internal IEnumerable<string> Files => files;

        internal string RootInstructionsTarget { get; } = hasProjectInstructions ? AiProjectInstructions.RelativePath : ".cratis/ai/rules/general.md";

        internal string NestedInstructionsTarget { get; } = hasProjectInstructions ? "../.cratis/ai/rules/project.md" : "../.cratis/ai/rules/general.md";

        internal void Add(string path, string target, bool isDirectory, bool preserveExisting = false)
        {
            // Instruction links are exempt: their target may be the project's own file, which is never a corpus file.
            if (!preserveExisting && !includeAbsentTargets && !HasTarget(target)) return;
            Plans.TryAdd(path, new(path, target, isDirectory, preserveExisting));
        }

        internal void AddShippedFile(string path, string target, string corpusFile)
        {
            // Preserve repository hooks and check for the adapter separately so older corpora get no dangling link.
            if (includeAbsentTargets || files.Contains(corpusFile, StringComparer.Ordinal))
            {
                Add(path, target, false, preserveExisting: true);
            }
        }

        internal void AddSkills(string path)
        {
            if (skills.Containers.Contains(path))
            {
                var names = files.Select(file => file.Split('/'))
                    .Where(parts => parts.Length >= 3 && parts[0] == "skills")
                    .Select(parts => parts[1]).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
                foreach (var name in names) Add($"{path}/{name}", $"../../.cratis/ai/skills/{name}", true, preserveExisting: true);
            }
            else if (skills.SharedSource && path != AiSkillLayout.SharedPath)
            {
                // Without managed skills there is nothing to share, so a path the user owns stays unplanned as before.
                if (includeAbsentTargets || HasTarget("../.cratis/ai/skills")) Plans.TryAdd(path, new(path, "../.agents/skills", true));
            }
            else
            {
                Add(path, "../.cratis/ai/skills", true);
            }
        }

        internal void AddRootInstructions() => Add("AGENTS.md", RootInstructionsTarget, false, preserveExisting: true);

        internal void AddCommands(string directory)
        {
            foreach (var prompt in files.Where(file => file.StartsWith("prompts/", StringComparison.Ordinal) && file.EndsWith(".prompt.md", StringComparison.Ordinal)))
            {
                var name = Path.GetFileName(prompt)[..^".prompt.md".Length];
                Add($"{directory}/{name}.md", $"../../.cratis/ai/{prompt}", false);
            }
        }

        internal void AddAgents(string directory, string suffix)
        {
            foreach (var agent in files.Where(file => file.StartsWith("agents/", StringComparison.Ordinal) && file.EndsWith(".md", StringComparison.Ordinal)))
            {
                var name = Path.GetFileNameWithoutExtension(agent);
                Add($"{directory}/{name}{suffix}", $"../../.cratis/ai/{agent}", false);
            }
        }

        bool HasTarget(string target)
        {
            var managed = target[(target.IndexOf(ManagedPrefix, StringComparison.Ordinal) + ManagedPrefix.Length)..];
            return files.Any(file => file == managed || file.StartsWith($"{managed}/", StringComparison.Ordinal));
        }
    }
}
