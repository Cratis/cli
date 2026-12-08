// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Templating;

namespace Cratis.Cli.Commands.Ai;

/// <summary>
/// Describes which harness skills paths are real folders the repository owns. The CLI never replaces such a folder
/// with a link; it links each managed skill into it instead.
/// </summary>
/// <param name="Containers">The skills paths, relative to the project, that are repository-owned folders.</param>
sealed record AiSkillLayout(IReadOnlySet<string> Containers)
{
    internal const string SharedPath = ".agents/skills";

    static readonly (string Harness, string Path)[] _skillsPaths =
    [
        ("claude", ".claude/skills"),
        ("codex", SharedPath),
        ("copilot", ".github/skills"),
        ("pi", ".pi/skills"),
        ("cursor", ".cursor/skills"),
        ("opencode", ".opencode/skills")
    ];

    /// <summary>Gets the layout without repository folders, where every skills path links to the managed corpus.</summary>
    internal static AiSkillLayout None { get; } = new(new HashSet<string>(StringComparer.Ordinal));

    /// <summary>Gets the layout where every skills path is a repository folder.</summary>
    internal static AiSkillLayout All { get; } = new(_skillsPaths.Select(entry => entry.Path).ToHashSet(StringComparer.Ordinal));

    /// <summary>Gets the layout where only the shared .agents/skills folder is a repository folder.</summary>
    internal static AiSkillLayout Shared { get; } = new(new HashSet<string>([SharedPath], StringComparer.Ordinal));

    internal static IEnumerable<string> SkillsPaths => _skillsPaths.Select(entry => entry.Path);

    /// <summary>Gets a value indicating whether the other harnesses discover skills through the shared folder.</summary>
    internal bool SharedSource => Containers.Contains(SharedPath);

    /// <summary>Finds the selected harnesses whose skills path is a repository folder.</summary>
    /// <param name="project">The project root.</param>
    /// <param name="harnesses">The selected harnesses.</param>
    /// <param name="operations">The guarded file operations that observe each probe.</param>
    /// <returns>The detected layout.</returns>
    internal static AiSkillLayout Detect(DirectoryInfo project, IEnumerable<string> harnesses, AiFileOperations operations)
    {
        var selected = harnesses.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var containers = _skillsPaths
            .Where(entry => selected.Contains(entry.Harness) && IsRepositoryFolder(project, entry.Path, operations))
            .Select(entry => entry.Path)
            .ToHashSet(StringComparer.Ordinal);
        return containers.Count == 0 ? None : new(containers);
    }

    /// <summary>Drops the recorded skills links whose path has since become a repository folder.</summary>
    /// <param name="project">The project root.</param>
    /// <param name="manifest">The recorded manifest.</param>
    /// <param name="operations">The guarded file operations that observe each probe.</param>
    /// <param name="warnings">Where to report each released path, when the caller reports warnings.</param>
    /// <returns>The manifest without the released integrations.</returns>
    internal static AiInstallationManifest Release(DirectoryInfo project, AiInstallationManifest manifest, AiFileOperations operations, List<string>? warnings)
    {
        if (manifest.Integrations is not { Count: > 0 } integrations) return manifest;
        var kept = new List<AiManagedIntegration>();
        foreach (var integration in integrations)
        {
            if (AiHarnessIntegrations.IsSkillIntegration(integration) && IsRepositoryFolder(project, integration.Path, operations))
            {
                warnings?.Add($"'{integration.Path}' is now a folder your repository owns; Cratis no longer manages it.");
                continue;
            }
            kept.Add(integration);
        }
        return kept.Count == integrations.Count ? manifest : manifest with { Integrations = kept };
    }

    static bool IsRepositoryFolder(DirectoryInfo project, string path, AiFileOperations operations)
    {
        var current = project.FullName;
        foreach (var component in path.Split('/'))
        {
            current = Path.Combine(current, component);
            operations.Observe("metadata", current);
            var info = new DirectoryInfo(current);
            if (!info.Exists || FileSystemLinks.IsLink(info)) return false;
        }
        return true;
    }
}
