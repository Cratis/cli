// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>Applies a resolved corpus selection to a project and reports what it replaced, added, or removed.</summary>
/// <param name="ownership">The fully validated destination plan.</param>
/// <param name="previous">The manifest of the previous installation.</param>
/// <param name="desired">The corpus assets to install, by destination.</param>
/// <param name="integrations">The planned harness integrations, by path.</param>
/// <param name="operations">The file operations to apply, or only report in a dry run.</param>
sealed class AiCorpusInstaller(
    AiOwnershipPlan ownership,
    AiInstallationManifest previous,
    Dictionary<string, AiCorpusAsset> desired,
    Dictionary<string, AiManagedIntegration> integrations,
    AiFileOperations operations)
{
    readonly Dictionary<string, AiManagedIntegration> _previousIntegrations = (previous.Integrations ?? []).ToDictionary(integration => integration.Path, StringComparer.Ordinal);

    internal List<string> Actions { get; } = [];

    internal List<string> Warnings { get; } = [];

    internal List<string> ModifiedPaths()
    {
        var modified = AiCorpusSynchronizer.ModifiedFiles(ownership, previous)
            .Where(destination => AiCorpusSynchronizer.PathExists(ManagedPath(destination))).ToList();
        modified.AddRange(AiCorpusSynchronizer.ModifiedIntegrations(ownership, previous)
            .Where(path => AiCorpusSynchronizer.PathExists(ownership.IntegrationPath(_previousIntegrations[path]))));
        return modified;
    }

    internal List<string> UnknownCollisions()
    {
        var collisions = desired.Keys
            .Where(destination => AiCorpusSynchronizer.PathExists(ManagedPath(destination)) && !previous.Files.Any(file => file.Destination == destination))
            .ToList();
        collisions.AddRange(integrations.Values
            .Where(plan => !plan.PreserveExisting && AiCorpusSynchronizer.PathExists(ownership.IntegrationPath(plan)) && !_previousIntegrations.ContainsKey(plan.Path) && !ownership.Matches(plan))
            .Select(plan => plan.Path));
        collisions.AddRange(ownership.UnownedIntegrations());
        return collisions;
    }

    internal List<string> UnchangeableModes() => [.. desired.Values
        .Select(asset => (asset.Destination, Path: ManagedPath(asset.Destination), Content: MarkedContent(asset), Source: asset.Path))
        .Where(file => AiCorpusFileModes.Change(file.Path, file.Content, file.Source) is { } mode && AiCorpusFileModes.Adds(file.Path, mode) && !AiCorpusFileModes.CanChange(file.Path))
        .Select(file => $"{file.Destination} (it must become executable, but its file mode cannot be changed here; another user may own it, or the file system may refuse mode changes)")];

    /// <summary>Describes every file and link change before any is made, with the content each path holds now and afterward.</summary>
    /// <returns>The intended changes, for the synchronization journal.</returns>
    internal IEnumerable<AiSyncOperation> PlannedOperations() =>
    [
        .. desired.Values.Select(asset => AiSyncJournal.Managed(asset.Destination, asset.Source, CurrentHash(asset.Destination), AiCorpusSynchronizer.Hash(MarkedContent(asset)))),
        .. previous.Files.Where(file => !desired.ContainsKey(file.Destination) && File.Exists(ManagedPath(file.Destination)))
            .Select(file => AiSyncJournal.Managed(file.Destination, file.Source, CurrentHash(file.Destination), null)),
        .. integrations.Values.Where(plan => !IsUserOwned(plan)).Select(AiSyncJournal.Integration)
    ];

    internal (List<AiManagedFile> Files, List<AiManagedIntegration> Integrations) Apply()
    {
        var files = InstallAssets();
        List<string> removed = [.. RemoveStaleFiles(), .. RemoveStaleIntegrations()];
        AiEmptyDirectories.Prune(ownership.ProjectPath, removed, operations, Warnings);
        return (files, InstallIntegrations());
    }

    static string MarkedContent(AiCorpusAsset asset)
    {
        if (asset.Vendored && AiPluginSource.IsLink(new FileInfo(asset.Path)))
        {
            throw new AiMcpConfigurationInvalid($"Plugin file '{asset.Source}' became a link; links are not installed.");
        }
        return AiCorpusMarker.Add(asset.Source, asset.Destination, File.ReadAllText(asset.Path));
    }

    string ManagedPath(string destination) => ownership.FilePath(destination);

    string? CurrentHash(string destination) => File.Exists(ManagedPath(destination)) ? AiCorpusSynchronizer.Hash(ownership.ReadFileBytes(destination)) : null;

    List<AiManagedFile> InstallAssets()
    {
        var installed = new List<AiManagedFile>();
        foreach (var asset in desired.Values.OrderBy(asset => asset.Destination, StringComparer.Ordinal))
        {
            var destination = ManagedPath(asset.Destination);
            var content = MarkedContent(asset);
            var hash = AiCorpusSynchronizer.Hash(content);
            var existed = File.Exists(destination);
            operations.CreateDirectoryFor(destination);
            var executable = operations.WriteCorpusFile(destination, content, asset.Path);
            installed.Add(new(asset.Source, asset.Destination, hash));
            Actions.Add($"{AssetAction(asset.Destination, existed)} {asset.Destination}");
            if (!executable) Warnings.Add($"Could not make {asset.Destination} executable: the file system did not apply the mode change. Run it through its interpreter, or move the project to a file system that keeps file modes.");
        }
        return installed;
    }

    string AssetAction(string destination, bool existed)
    {
        if (existed) return "Updated";
        return previous.Files.Any(file => file.Destination == destination) ? "Restored" : "Added";
    }

    List<string> RemoveStaleFiles()
    {
        var removed = new List<string>();
        foreach (var existing in previous.Files.Where(file => !desired.ContainsKey(file.Destination)))
        {
            var destination = ManagedPath(existing.Destination);
            if (!File.Exists(destination)) continue;
            operations.DeleteFile(destination);
            Actions.Add($"Removed {existing.Destination}");
            removed.Add($"{AiCorpusSynchronizer.ManagedRoot}/{existing.Destination}");
        }
        return removed;
    }

    List<string> RemoveStaleIntegrations()
    {
        var removed = new List<string>();
        foreach (var existing in _previousIntegrations.Values.Where(integration => !integrations.ContainsKey(integration.Path)))
        {
            if (!AiHarnessIntegrations.Delete(ownership, existing, operations)) continue;
            Actions.Add($"Removed {existing.Path}");
            removed.Add(existing.Path);
        }
        return removed;
    }

    List<AiManagedIntegration> InstallIntegrations()
    {
        var installed = new List<AiManagedIntegration>();

        // Links that lead through the shared skills path are settled before it, so one that still follows an old
        // target is replaced before that path itself changes.
        foreach (var plan in integrations.Values.OrderBy(plan => plan.Path == AiSkillLayout.SharedPath).ThenBy(plan => plan.Path, StringComparer.Ordinal))
        {
            if (IsUserOwned(plan))
            {
                WarnWhenRepositorySkillWins(plan);
                WarnWhenRepositoryHooksWin(plan);
                continue;
            }
            if (!ownership.Matches(plan)) Reconfigure(plan);
            installed.Add(plan);
        }
        return installed;
    }

    void WarnWhenRepositorySkillWins(AiManagedIntegration plan)
    {
        var separator = plan.Path.LastIndexOf('/');
        if (separator < 0 || !AiHarnessIntegrations.IsSkillsPath(plan.Path[..separator]) || ownership.Matches(plan)) return;
        Warnings.Add($"Kept the repository's '{plan.Path}'; the managed skill '{plan.Path[(separator + 1)..]}' is not linked there.");
    }

    void WarnWhenRepositoryHooksWin(AiManagedIntegration plan)
    {
        var warning = plan.Path switch
        {
            AiHarnessIntegrations.CodexHooksPath => "Kept the repository's '.codex/hooks.json'; the Cratis shell-command guards are NOT active in Codex. Merge the `PreToolUse` entry from `.cratis/ai/harnesses/codex/hooks.json` into it, or remove it and run `cratis ai update`.",
            AiHarnessIntegrations.CopilotHooksPath => "Kept the repository's '.github/hooks/cratis-ai.json'; the Cratis shell-command guards are NOT active in GitHub Copilot. Remove or rename it and run `cratis ai update`.",
            AiHarnessIntegrations.CursorHooksPath => "Kept the repository's '.cursor/hooks.json'; the Cratis shell-command guards are NOT active in Cursor. Merge the `beforeShellExecution` entry from `.cratis/ai/harnesses/cursor/hooks.json` into it, or remove it and run `cratis ai update`.",
            AiHarnessIntegrations.OpenCodePluginPath => "Kept the repository's '.opencode/plugins/cratis-ai.js'; the Cratis shell-command guards are NOT active in OpenCode. Remove or rename it and run `cratis ai update`.",
            _ => null
        };
        if (warning is not null && !ownership.Matches(plan)) Warnings.Add(warning);
    }

    bool IsUserOwned(AiManagedIntegration plan)
    {
        if (_previousIntegrations.ContainsKey(plan.Path)) return false;
        return (plan.PreserveExisting && AiCorpusSynchronizer.PathExists(ownership.IntegrationPath(plan))) || ownership.Matches(plan);
    }

    void Reconfigure(AiManagedIntegration plan)
    {
        var exists = AiCorpusSynchronizer.PathExists(ownership.IntegrationPath(plan));
        var restored = !exists && _previousIntegrations.ContainsKey(plan.Path);
        if (exists) AiHarnessIntegrations.Delete(ownership, plan, operations);
        AiHarnessIntegrations.Create(ownership, plan, operations);
        Actions.Add($"{(restored ? "Restored" : "Configured")} {plan.Path}");
    }
}
