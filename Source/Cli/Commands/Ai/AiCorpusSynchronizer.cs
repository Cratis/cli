// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Version;

namespace Cratis.Cli.Commands.Ai;

/// <summary>Synchronizes only the files and harness integrations recorded as Cratis-owned in a project.</summary>
public static class AiCorpusSynchronizer
{
    internal const string ManagedRoot = ".cratis/ai";
    internal const string ConfigurationPath = ".cratis/ai.json";
    internal const string ManifestPath = ".cratis/ai.manifest.json";
    static readonly JsonSerializerOptions _serializerOptions = new() { WriteIndented = true };

    /// <summary>Installs or updates the selected corpus, preserving changed and unknown files.</summary>
    /// <param name="projectPath">The consuming repository root.</param>
    /// <param name="corpusPath">The Cratis AI repository root.</param>
    /// <param name="configuration">The requested harnesses, profiles, and languages.</param>
    /// <param name="force">Whether modified managed files may be replaced or removed.</param>
    /// <param name="dryRun">Whether to report the changes instead of making them.</param>
    /// <returns>The changes made, or that would be made, and files requiring user attention.</returns>
    public static SyncResult Synchronize(string projectPath, string corpusPath, AiConfiguration configuration, bool force = false, bool dryRun = false) => Synchronize(projectPath, corpusPath, configuration, new(force, new(dryRun)));

    /// <summary>Reads the selections offered by a Cratis AI corpus.</summary>
    /// <param name="corpusPath">The Cratis AI repository root.</param>
    /// <returns>The harnesses, profiles, and languages published by the corpus manifest.</returns>
    public static AiConfiguration Available(string corpusPath)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(corpusPath, ManagedRoot, "manifest.json")));
        return new(ReadArray(manifest, "harnesses"), ReadArray(manifest, "profiles"), ReadArray(manifest, "languages"));
    }

    /// <summary>Returns configured and locally modified managed files without changing the project.</summary>
    /// <param name="projectPath">The consuming repository root.</param>
    /// <returns>The current installation state.</returns>
    public static AiStatus Status(string projectPath) => Status(projectPath, new(false));

    /// <summary>Removes only unchanged managed files and Cratis-created harness integrations.</summary>
    /// <param name="projectPath">The consuming repository root.</param>
    /// <param name="force">Whether modified managed files may be removed.</param>
    /// <param name="dryRun">Whether to report the removals instead of making them.</param>
    /// <returns>The changes made, or that would be made, and files requiring user attention.</returns>
    public static SyncResult Uninstall(string projectPath, bool force = false, bool dryRun = false) => Uninstall(projectPath, force, dryRun, new(dryRun));

    /// <summary>Gets the immutable Git revision for a corpus checkout, or its last-write timestamp when it is not a Git checkout.</summary>
    /// <param name="corpusPath">The Cratis AI repository root.</param>
    /// <returns>The source revision identity.</returns>
    public static string Revision(string corpusPath)
    {
        using var process = Process.Start(AiCorpusSource.Git(["-C", corpusPath, "rev-parse", "HEAD"]));
        if (process is not null)
        {
            var revision = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();
            if (process.ExitCode == 0 && revision.Length > 0) return revision;
        }
        return Directory.GetLastWriteTimeUtc(corpusPath).ToString("O");
    }

    internal static SyncResult Synchronize(string projectPath, string corpusPath, AiConfiguration configuration, AiCorpusExecution execution)
    {
        projectPath = AiProjectPaths.PhysicalRoot(projectPath, requireExists: false);

        // Validate and resolve third-party content before the journal can write anything in the project.
        var plugins = configuration.Plugins ?? ReadPlugins(projectPath) ?? [];
        AiPluginReference.Validate(plugins);
        List<(AiPluginReference Plugin, AiCorpus Checkout)> checkouts = [];
        try
        {
            foreach (var plugin in plugins) checkouts.Add((plugin, AiPluginSource.Fetch(projectPath, plugin)));
            var warnings = new List<string>();
            if (checkouts.Count > 0) corpusPath = AiProjectPaths.PhysicalRoot(corpusPath);
            var selection = AiPluginResolver.Resolve(corpusPath, checkouts, warnings);
            return Synchronize(projectPath, corpusPath, configuration, execution, selection, warnings);
        }
        finally
        {
            foreach (var (_, checkout) in checkouts) checkout.Dispose();
        }
    }

    internal static AiStatus Status(string projectPath, AiFileOperations operations)
    {
        projectPath = AiProjectPaths.PhysicalRoot(projectPath, requireExists: false);
        var recorded = ReadManifest(projectPath);
        var ownership = AiOwnershipPlan.Create(new DirectoryInfo(projectPath), new(recorded, [], []), operations);
        var manifest = ownership.Previous;
        operations.Observe("configuration", projectPath);
        var configuration = ReadConfiguration(projectPath);
        var modified = ModifiedFiles(ownership, manifest);
        modified.AddRange(ModifiedIntegrations(ownership, manifest));
        operations.Observe("mcp", projectPath);
        modified.AddRange(AiMcpPlan.Drift(projectPath, manifest));
        modified.AddRange(AiMcpPlan.RootProblems(projectPath, configuration, manifest));
        return new(configuration, manifest.SourceRevision, DistinctOrdered(modified), manifest.UnsupportedMcpServers ?? [], manifest.McpServers ?? [], manifest.McpExtensions ?? [], manifest.Plugins);
    }

    internal static SyncResult Uninstall(string projectPath, bool force, bool dryRun, AiFileOperations operations)
    {
        projectPath = AiProjectPaths.PhysicalRoot(projectPath, requireExists: false);
        var recorded = ReadManifest(projectPath);
        var warnings = new List<string>();
        var ownership = AiOwnershipPlan.Create(new DirectoryInfo(projectPath), new(recorded, [], []), operations, warnings);
        var manifest = ownership.Previous;
        var ownershipWarnings = warnings.Count > 0 ? warnings : null;
        if (ownership.UnownedIntegrations() is { Count: > 0 } unowned) return new([], DistinctOrdered(unowned), Warnings: ownershipWarnings);
        operations.Observe("mcp", projectPath);
        var mcp = AiMcpPlan.Removal(projectPath, manifest);
        if (mcp.Conflicts.Count > 0) return new([], mcp.Conflicts, Warnings: ownershipWarnings);
        var modified = ModifiedFiles(ownership, manifest);
        modified.AddRange(ModifiedIntegrations(ownership, manifest));
        if (modified.Count > 0 && !force) return new([], DistinctOrdered(modified), Warnings: ownershipWarnings);

        var actions = new List<string>();
        operations.ReportModeWarning = warnings.Add;
        List<string> removed = [.. RemoveManagedFiles(ownership, manifest, operations, actions), .. RemoveManagedIntegrations(ownership, manifest, operations, actions)];
        AiEmptyDirectories.Prune(ownership.ProjectPath, removed, operations, warnings);

        mcp.Apply(operations);
        actions.AddRange(mcp.Actions);
        var manifestPath = AiProjectPaths.Within(projectPath, ManifestPath);
        if (File.Exists(manifestPath)) operations.DeleteFile(manifestPath);
        return new(actions, [], Warnings: warnings.Count > 0 ? warnings : null);
    }

    internal static AiConfiguration ReadConfiguration(string projectPath) =>
        ReadConfigurationIfPresent(projectPath) ?? throw new InvalidOperationException("No .cratis/ai.json exists. Run 'cratis ai install' first.");

    internal static AiConfiguration? ReadConfigurationIfPresent(string projectPath, bool requireProject = true)
    {
        var path = AiProjectPaths.Within(AiProjectPaths.PhysicalRoot(projectPath, requireExists: requireProject), ConfigurationPath);
        if (!File.Exists(path)) return null;
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return new(ReadArray(document, "harnesses"), ReadArray(document, "profiles"), ReadArray(document, "languages"), AiMcpConfiguration.Read(document.RootElement), AiPluginReference.Read(document.RootElement));
    }

    internal static List<string> ModifiedFiles(AiOwnershipPlan ownership, AiInstallationManifest manifest) => [.. manifest.Files
        .Where(file => !MatchesFile(ownership, file, legacy: manifest.FileHashVersion is null))
        .Select(file => file.Destination)];

    internal static List<string> ModifiedIntegrations(AiOwnershipPlan ownership, AiInstallationManifest manifest) => [.. (manifest.Integrations ?? [])
        .Where(integration => !ownership.Matches(integration))
        .Select(integration => integration.Path)];

    internal static string Hash(string content) => Hash(Encoding.UTF8.GetBytes(content));

    internal static bool PathExists(string path)
    {
        try
        {
            _ = File.GetAttributes(path);
            return true;
        }
        catch (FileNotFoundException)
        {
            return new FileInfo(path).LinkTarget is not null || new DirectoryInfo(path).LinkTarget is not null;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
    }

    internal static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    static SyncResult Synchronize(string projectPath, string corpusPath, AiConfiguration configuration, AiCorpusExecution execution, AiPluginSelection plugins, List<string> warnings)
    {
        var (force, operations, writeOnlyProfiles, acceptMovedTags, runningCliVersion) = execution;
        runningCliVersion ??= VersionCommand.GetCliVersion();
        var dryRun = operations.DryRun;
        using var journal = AiSyncJournal.Open(projectPath, operations);
        var recovery = journal.Recover(ReadManifest(projectPath));
        if (recovery.Conflicts.Count > 0) return new([], DistinctOrdered(recovery.Conflicts));
        var recorded = recovery.Manifest;
        var previousManifest = CompleteRecovery(projectPath, operations, journal, recovery, runningCliVersion);

        var moved = AiPluginTags.Moved(recorded.Plugins, plugins.Installed);
        if (moved.Count > 0 && !acceptMovedTags) return new([], [.. moved.Select(tag => tag.Refusal)], Warnings: warnings);
        warnings.AddRange(moved.Select(tag => tag.Accepted));

        journal.EnsureLockIgnored();
        corpusPath = AiProjectPaths.PhysicalRoot(corpusPath);
        var requestedProfiles = configuration.Profiles;
        configuration = AiMigrationProfiles.DropRetired(corpusPath, configuration, warnings);
        var corpusAssets = AiCorpusResolver.Resolve(corpusPath, configuration, warnings).ToArray();
        AiOwnershipPlan.ValidateSources(corpusPath, corpusAssets);
        AiCorpusAsset[] assets = [.. corpusAssets, .. plugins.Assets];
        var ownership = AiOwnershipPlan.Create(new DirectoryInfo(projectPath), new(recorded, assets, configuration.Harnesses), operations, warnings);
        var previous = ownership.Previous;
        operations.Observe("configuration", projectPath);
        var saved = ReadConfigurationIfPresent(projectPath, requireProject: false);
        configuration = configuration with { McpServers = configuration.McpServers ?? saved?.McpServers };
        if (!writeOnlyProfiles && saved is not null)
        {
            AiMigrationProfiles.WarnRetired(corpusPath, saved.Profiles.Except(requestedProfiles, StringComparer.Ordinal), warnings);
        }
        AiProjectPaths.Within(projectPath, AiMcpDescriptor.RelativePath);
        var desired = assets.ToDictionary(asset => asset.Destination, StringComparer.Ordinal);
        operations.Observe("mcp", projectPath);
        var mcp = AiMcpPlan.Create(projectPath, AiMcpDescriptor.Read(AiProjectPaths.PhysicalRoot(corpusPath)), configuration, AiCorpusProfiles.Selected(corpusPath, configuration), previous, HasPiBridge(desired));
        var ownershipWarnings = warnings.Count > 0 ? warnings : null;
        if (mcp.Conflicts.Count > 0) return new([], mcp.Conflicts, mcp.Unsupported, ownershipWarnings);
        operations.Observe("instructions", projectPath);
        var projectInstructionsSource = AiProjectInstructions.Find(new DirectoryInfo(projectPath));
        var projectInstructionsMigration = AiProjectInstructions.Plan(new DirectoryInfo(projectPath), projectInstructionsSource, operations);
        var integrationPlans = AiHarnessIntegrations.Plan(configuration.Harnesses, desired.Keys, projectInstructionsSource is not null, skills: ownership.SkillLayout);
        var installer = new AiCorpusInstaller(ownership, previous, desired, integrationPlans, operations);
        var modified = installer.ModifiedPaths();

        if (installer.UnknownCollisions() is { Count: > 0 } unknownCollisions) return new([], DistinctOrdered(unknownCollisions), mcp.Unsupported, ownershipWarnings);
        if (modified.Count > 0 && !force) return new([], DistinctOrdered(modified), mcp.Unsupported, ownershipWarnings);

        if (!dryRun && installer.UnchangeableModes() is { Count: > 0 } unchangeableModes) return new([], [.. unchangeableModes.Order(StringComparer.Ordinal)], mcp.Unsupported, ownershipWarnings);

        installer.Warnings.AddRange(warnings);
        operations.ReportModeWarning = installer.Warnings.Add;
        if (recovery.Recovered > 0) installer.Actions.Add($"Recovered {recovery.Recovered} completed changes from an interrupted synchronization");
        journal.Begin([.. installer.PlannedOperations(), .. AiSyncJournal.Instructions(projectPath, projectInstructionsMigration), .. AiSyncJournal.Mcp(mcp.Installed)], plugins.Installed.Length == 0 ? null : plugins.Installed);
        AiProjectInstructions.Migrate(new DirectoryInfo(projectPath), projectInstructionsMigration, installer.Actions, operations);

        var (installed, installedIntegrations) = installer.Apply();
        mcp.Apply(operations);
        installer.Actions.AddRange(mcp.Actions);
        WriteConfiguration(projectPath, configuration, operations, writeOnlyProfiles);
        var manifest = new AiInstallationManifest(
            Revision(corpusPath),
            [.. installed.OrderBy(file => file.Destination, StringComparer.Ordinal)],
            [.. installedIntegrations.OrderBy(integration => integration.Path, StringComparer.Ordinal)],
            mcp.Installed,
            mcp.Unsupported,
            mcp.Extensions)
        {
            FileHashVersion = AiInstallationManifest.ByteHashVersion,
            Plugins = plugins.Installed.Length == 0 ? null : plugins.Installed
        };
        WriteManifest(projectPath, manifest, previousManifest, runningCliVersion, operations);
        journal.Complete();
        return new(installer.Actions, [], mcp.Unsupported, installer.Warnings);
    }

    static IReadOnlyList<AiPluginReference>? ReadPlugins(string projectPath)
    {
        var path = AiProjectPaths.Within(projectPath, ConfigurationPath);
        if (!File.Exists(path)) return null;
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return AiPluginReference.Read(document.RootElement);
    }

    static bool MatchesFile(AiOwnershipPlan ownership, AiManagedFile file, bool legacy)
    {
        if (!File.Exists(ownership.FilePath(file.Destination))) return false;
        var bytes = ownership.ReadFileBytes(file.Destination);
        if (string.Equals(Hash(bytes), file.Hash, StringComparison.Ordinal)) return true;
        if (!legacy) return false;

        using var reader = new StreamReader(new MemoryStream(bytes));
        return string.Equals(Hash(reader.ReadToEnd()), file.Hash, StringComparison.Ordinal);
    }

    static bool HasPiBridge(Dictionary<string, AiCorpusAsset> desired) =>
        desired.ContainsKey("harnesses/pi/extensions/cratis-mcp.ts") || desired.ContainsKey("harnesses/pi/extensions/cratis-mcp/index.ts");

    static string[] DistinctOrdered(IEnumerable<string> values) => [.. values.Distinct(StringComparer.Ordinal).Order()];

    static List<string> RemoveManagedFiles(AiOwnershipPlan ownership, AiInstallationManifest manifest, AiFileOperations operations, List<string> actions)
    {
        var removed = new List<string>();
        foreach (var file in manifest.Files)
        {
            var path = ownership.FilePath(file.Destination);
            if (!File.Exists(path)) continue;
            operations.DeleteFile(path);
            actions.Add($"Removed {file.Destination}");
            removed.Add($"{ManagedRoot}/{file.Destination}");
        }
        return removed;
    }

    static List<string> RemoveManagedIntegrations(AiOwnershipPlan ownership, AiInstallationManifest manifest, AiFileOperations operations, List<string> actions)
    {
        var removed = new List<string>();
        foreach (var integration in manifest.Integrations ?? [])
        {
            if (!AiHarnessIntegrations.Delete(ownership, integration, operations)) continue;
            actions.Add($"Removed {integration.Path}");
            removed.Add(integration.Path);
        }
        return removed;
    }

    /// <summary>
    /// Reads an optional array of strings. A configuration may legitimately omit a dimension it does not
    /// constrain, and an absent property must read as "unconstrained" rather than throwing: the property
    /// accessor reports a missing key as a dictionary lookup failure, which says nothing about the file.
    /// </summary>
    /// <param name="document">The parsed configuration or manifest document.</param>
    /// <param name="name">The property to read.</param>
    /// <returns>The values, or an empty array when the property is absent.</returns>
    static string[] ReadArray(JsonDocument document, string name) =>
        document.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray().Select(item => item.GetString()!)]
            : [];

    static AiInstallationManifest ReadManifest(string projectPath)
    {
        var path = AiProjectPaths.Within(AiProjectPaths.PhysicalRoot(projectPath, requireExists: false), ManifestPath);
        if (!File.Exists(path)) return new("unknown", [], []);
        try
        {
            return AiManifestCompatibility.Read(File.ReadAllText(path)) ?? throw AiOwnershipPlan.Invalid("manifest", ManifestPath);
        }
        catch (JsonException)
        {
            throw AiOwnershipPlan.Invalid("manifest", ManifestPath);
        }
    }

    static void WriteConfiguration(string projectPath, AiConfiguration configuration, AiFileOperations operations, bool writeOnlyProfiles)
    {
        var path = AiProjectPaths.Within(projectPath, ConfigurationPath);
        var document = File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path))!.AsObject() : [];
        if (writeOnlyProfiles)
        {
            document["profiles"] = JsonSerializer.SerializeToNode(configuration.Profiles);
        }
        else
        {
            document["schemaVersion"] = AiConfiguration.SchemaVersion;
            document["harnesses"] = JsonSerializer.SerializeToNode(configuration.Harnesses);
            document["profiles"] = JsonSerializer.SerializeToNode(configuration.Profiles);
            document["languages"] = JsonSerializer.SerializeToNode(configuration.Languages);
            if (configuration.McpServers is not null) document["mcpServers"] = AiMcpConfiguration.ToJson(configuration.McpServers);
        }
        operations.CreateDirectoryFor(path);
        operations.WriteAllTextAtomically(path, document.ToJsonString(_serializerOptions));
    }

    static AiInstallationManifest CompleteRecovery(string projectPath, AiFileOperations operations, AiSyncJournal journal, AiSyncRecovery recovery, string runningCliVersion)
    {
        var recorded = recovery.Manifest;
        if (!journal.Pending) return recorded;

        // The recovered ownership is made durable before the journal that proves it is removed.
        if (recovery.Recovered > 0) recorded = WriteManifest(projectPath, recorded, null, runningCliVersion, operations);
        journal.Complete();
        return recorded;
    }

    static AiInstallationManifest WriteManifest(string projectPath, AiInstallationManifest manifest, AiInstallationManifest? previous, string runningCliVersion, AiFileOperations operations)
    {
        var path = AiProjectPaths.Within(projectPath, ManifestPath);
        var written = AiManifestCompatibility.ForWriting(manifest, previous, runningCliVersion);
        var content = JsonSerializer.Serialize(written, _serializerOptions);
        if (!operations.DryRun && ManifestMatches(path, content)) return written;

        operations.CreateDirectoryFor(path);
        operations.WriteAllTextAtomically(path, content);
        return written;
    }

    static bool ManifestMatches(string path, string content) =>
        File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(Encoding.UTF8.GetBytes(content));
}

/// <summary>The result of an install, update, or uninstall operation.</summary>
/// <param name="Actions">The files added, changed, or removed.</param>
/// <param name="Conflicts">Managed files that were changed locally or user-owned paths that would be overwritten.</param>
/// <param name="UnsupportedMcpServers">Selected servers without a supported adapter.</param>
/// <param name="Warnings">Items needing attention, such as ignored manifest entries or scripts that could not be made executable.</param>
public sealed record SyncResult(IReadOnlyList<string> Actions, IReadOnlyList<string> Conflicts, IReadOnlyList<string>? UnsupportedMcpServers = null, IReadOnlyList<string>? Warnings = null);

/// <summary>Read-only installation state.</summary>
/// <param name="Configuration">The configured selection.</param>
/// <param name="SourceRevision">The corpus revision used to synchronize.</param>
/// <param name="ModifiedFiles">Managed files or integrations changed or removed locally.</param>
/// <param name="UnsupportedMcpServers">Selected servers without a supported adapter.</param>
/// <param name="McpServers">Installed native server members.</param>
/// <param name="McpExtensions">Native extensions providing MCP servers.</param>
/// <param name="Plugins">The installed third-party plugins.</param>
public sealed record AiStatus(AiConfiguration Configuration, string SourceRevision, IReadOnlyList<string> ModifiedFiles, IReadOnlyList<string>? UnsupportedMcpServers = null, IReadOnlyList<AiManagedMcpServer>? McpServers = null, IReadOnlyList<string>? McpExtensions = null, IReadOnlyList<AiInstalledPlugin>? Plugins = null);
