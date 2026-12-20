// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Cratis.Templating;

namespace Cratis.Cli.Commands.Ai;

/// <summary>
/// Records what a synchronization intends to change before it changes anything, so an interrupted run can be retried.
/// The ownership manifest is written last; until then this journal is the only evidence that a file on disk was put
/// there by the CLI. It holds paths and content hashes only, never configuration values.
/// </summary>
sealed class AiSyncJournal : IDisposable
{
    internal const string RelativePath = ".cratis/ai.journal.json";
    internal const string LockPath = $".cratis/{LockFileName}";
    internal const int CurrentVersion = 1;

    /// <summary>
    /// The version written when the run installs plugins. Released CLIs refuse any version but 1 before changing anything,
    /// so they cannot adopt an interrupted run's plugin skills into an ownership manifest that carries no guard yet.
    /// </summary>
    internal const int PluginVersion = 2;
    internal const string LockFileName = "ai.journal.lock";
    internal const string IgnorePath = ".cratis/.gitignore";
    const string FileKind = "file";
    const string IntegrationKind = "integration";
    const string InstructionsKind = "instructions";
    const string InstructionsSourceKind = "instructionsSource";
    const string McpKind = "mcp";
    static readonly JsonSerializerOptions _serializerOptions = new() { WriteIndented = true };
    readonly string _project;
    readonly AiFileOperations _files;
    List<AiSyncOperation> _operations = [];
    IReadOnlyList<AiInstalledPlugin>? _plugins;
    FileStream? _lock;

    AiSyncJournal(string project, AiFileOperations files)
    {
        _project = project;
        _files = files;
    }

    /// <summary>Gets whether an earlier synchronization left its journal behind.</summary>
    internal bool Pending { get; private set; }

    /// <inheritdoc/>
    public void Dispose()
    {
        // The lock file stays: removing it while it is held would let a second synchronization lock a new file at the path.
        _lock?.Dispose();
        _lock = null;
    }

    /// <summary>Takes the synchronization lock and reads the journal an interrupted run left behind.</summary>
    /// <param name="project">The physical project root.</param>
    /// <param name="files">The file operations; a dry run neither locks nor writes.</param>
    /// <returns>The journal.</returns>
    internal static AiSyncJournal Open(string project, AiFileOperations files)
    {
        var journal = new AiSyncJournal(project, files);
        try
        {
            // A project without a .cratis directory has nothing to recover; it is locked once the first write is certain.
            if (!files.DryRun && Directory.Exists(Path.Combine(project, ".cratis"))) journal.Lock();
            journal.Read();
            return journal;
        }
        catch
        {
            journal.Dispose();
            throw;
        }
    }

    internal static AiSyncOperation Managed(string destination, string source, string? before, string? after) => new(FileKind, destination, before, after, source);

    internal static AiSyncOperation Integration(AiManagedIntegration integration) => new(IntegrationKind, integration.Path, null, null, Integration: integration);

    internal static IEnumerable<AiSyncOperation> Mcp(IEnumerable<AiManagedMcpServer> installed) => installed
        .GroupBy(entry => entry.Path, StringComparer.Ordinal)
        .Select(file => new AiSyncOperation(McpKind, file.Key, null, null, Members: [.. file.Select(entry => new AiSyncMember(entry.Harness, entry.Collection, entry.Id))]));

    /// <summary>
    /// Describes the project instructions migration; the destination is last because it is written last. A split also
    /// records the source it reads, because the concern files may only be rolled back while that source is intact.
    /// </summary>
    /// <param name="project">The physical project root.</param>
    /// <param name="migration">The planned migration, if any.</param>
    /// <returns>The intended writes.</returns>
    internal static IEnumerable<AiSyncOperation> Instructions(string project, AiProjectInstructions.Migration? migration)
    {
        if (migration is null) yield break;
        var destination = migration.Destination.FullName;
        if (migration.Index is null)
        {
            if (!AiCorpusSynchronizer.PathExists(destination)) yield return Instruction(project, destination, AiCorpusSynchronizer.Hash(File.ReadAllBytes(migration.Source.FullName)));
            yield break;
        }
        yield return new(InstructionsSourceKind, Relative(project, migration.Source.FullName), Current(migration.Source.FullName), null);
        foreach (var section in migration.Sections) yield return Instruction(project, section.Path.FullName, AiCorpusSynchronizer.Hash(section.Content));
        yield return Instruction(project, destination, AiCorpusSynchronizer.Hash(migration.Index));
    }

    /// <summary>Ignores an acquired lock in Git once the synchronization may write to the project.</summary>
    internal void EnsureLockIgnored()
    {
        if (_lock is null || !IsInGitWorkTree(_project)) return;

        // Like the lock, this is local journal infrastructure, not a corpus asset to be uninstalled.
        var path = AiProjectPaths.Within(_project, IgnorePath);
        var content = File.Exists(path) ? File.ReadAllBytes(path) : [];
        ReadOnlySpan<byte> lines = content;
        if (lines.StartsWith(Encoding.UTF8.Preamble)) lines = lines[Encoding.UTF8.Preamble.Length..];

        var entry = Encoding.UTF8.GetBytes(LockFileName);
        if (ContainsIgnoreRule(lines, entry)) return;

        var separator = lines.IsEmpty || lines[^1] == (byte)'\n' ? ""u8 : "\n"u8;
        _files.WriteAllBytesAtomically(path, [.. content, .. separator, .. entry, (byte)'\n'], () => AiProjectPaths.Within(_project, IgnorePath));
    }

    /// <summary>
    /// Folds the completed operations of an interrupted run into the recorded ownership. An operation is complete only
    /// when the path holds exactly what the journal expected; content that merely equals the corpus is never adopted.
    /// </summary>
    /// <param name="recorded">The ownership manifest on disk.</param>
    /// <returns>The recovered ownership, and the paths changed since the interruption.</returns>
    internal AiSyncRecovery Recover(AiInstallationManifest recorded)
    {
        if (!Pending) return new(recorded, [], 0);
        var project = new DirectoryInfo(_project);
        AiOwnershipPlan.Create(project, new(RetireNestedUnderJournaledLinks(recorded), [], []), _files, []);
        var journaled = new AiInstallationManifest(
            "journal",
            [.. Of(FileKind).Select(operation => new AiManagedFile(operation.Source!, operation.Path, (operation.After ?? operation.Before)!))],
            [.. Of(IntegrationKind).Select(operation => operation.Integration!)]);
        var probe = AiOwnershipPlan.Create(project, new(journaled, [], []), _files, []);
        var conflicts = new List<string>();
        var recovered = 0;
        var files = RecoverFiles(recorded, probe, conflicts, ref recovered);
        var integrations = RecoverIntegrations(recorded, probe, ref recovered);
        var servers = (recorded.McpServers ?? []).ToList();
        recovered += RecoverMcp(servers);
        RecoverInstructions(probe, conflicts);

        // Plugin skills adopted here are written to the manifest before the run continues, so the manifest must record the plugins to be guarded.
        var plugins = recorded.Plugins is { Count: > 0 } ? recorded.Plugins : _plugins ?? recorded.Plugins;
        return new(recorded with { Files = files, Integrations = integrations, McpServers = servers, Plugins = plugins }, conflicts, recovered);
    }

    /// <summary>Persists the intent of this run before its first write.</summary>
    /// <param name="operations">Every change the run intends to make.</param>
    /// <param name="plugins">The plugins the run installs, if any; they make the journal one that released CLIs refuse.</param>
    /// <exception cref="AiMcpConfigurationInvalid">When another synchronization left a journal while this one was planned.</exception>
    internal void Begin(IEnumerable<AiSyncOperation> operations, IReadOnlyList<AiInstalledPlugin>? plugins = null)
    {
        if (_files.DryRun) return;
        if (_lock is null)
        {
            Lock();
            if (File.Exists(AiProjectPaths.Within(_project, RelativePath))) throw Refused("appeared while this synchronization was being planned");
            EnsureLockIgnored();
        }
        _operations = [.. operations];
        _plugins = plugins is { Count: > 0 } ? plugins : null;
        _files.Journal = this;
        Save();
    }

    /// <summary>Records the exact content an MCP client file is about to receive; the content itself is not kept.</summary>
    /// <param name="path">The file about to be written.</param>
    /// <param name="content">The content about to be written.</param>
    internal void BeforeWrite(string path, string content)
    {
        var relative = Relative(_project, path);
        var index = _operations.FindIndex(operation => operation.Kind == McpKind && operation.Path == relative);
        if (index < 0) return;
        _operations[index] = _operations[index] with { Before = Current(path), After = AiCorpusSynchronizer.Hash(content) };
        Save();
    }

    /// <summary>Removes the journal; call only once the ownership manifest is durable.</summary>
    internal void Complete()
    {
        _files.Journal = null;
        Pending = false;
        var path = AiProjectPaths.Within(_project, RelativePath);
        if (File.Exists(path)) _files.DeleteFile(path);
    }

    static AiSyncOperation Instruction(string project, string path, string after) => new(InstructionsKind, Relative(project, path), Current(path), after);

    static string Relative(string project, string path) => Path.GetRelativePath(project, path).Replace(Path.DirectorySeparatorChar, '/');

    static string? Current(string path) => File.Exists(path) ? AiCorpusSynchronizer.Hash(File.ReadAllBytes(path)) : null;

    static string Changed(string path) => $"{path} (changed after an interrupted synchronization; restore or remove it, then run again. To abandon the recovery instead, review the listed files and remove {RelativePath})";

    static bool Supersedes(AiManagedIntegration link, AiManagedIntegration recorded) =>
        Nests(recorded.Path, link.Path) || (recorded.Path == link.Path && recorded.Target != link.Target);

    static bool Nests(string path, string parent) => path.StartsWith($"{parent}/", StringComparison.Ordinal);

    static bool IsNeither(string? state, AiSyncOperation operation) => state is not null && state != operation.Before && state != operation.After;

    static bool IsContained(string? path) =>
        !string.IsNullOrWhiteSpace(path) && !Path.IsPathRooted(path) && path[0] != '/' && path.IndexOfAny(['\\', ':', '\0']) < 0 && !path.Split('/').Contains("..", StringComparer.Ordinal);

    static bool IsWellFormed(AiSyncOperation? operation) => operation is not null && IsContained(operation.Path) && operation.Kind switch
    {
        FileKind => IsContained(operation.Source) && (operation.After ?? operation.Before) is not null,
        IntegrationKind => operation.Integration is { Target: not null } integration && integration.Path == operation.Path,
        InstructionsKind => AiProjectInstructions.IsProjectOwned(operation.Path),
        InstructionsSourceKind => true,
        McpKind => (operation.Members ?? []).All(member => member is { Harness: not null, Collection: not null, Id: not null }),
        _ => false
    };

    static AiMcpConfigurationInvalid Refused(string reason) => new($"The AI synchronization journal {RelativePath} {reason}. It records an interrupted synchronization and was kept. Use a CLI that understands it, or review it and remove it to abandon the recovery.");

    static string Orphaned(string path) => $"{path} (written by an interrupted split of the project instructions, which have changed or are gone since; it may be the only copy and was kept. Restore the instructions, or review it and remove {RelativePath} to abandon the recovery)";

    static bool IsInGitWorkTree(string project)
    {
        for (var directory = new DirectoryInfo(project); directory is not null; directory = directory.Parent)
        {
            var marker = Path.Combine(directory.FullName, ".git");
            if (Directory.Exists(marker) || File.Exists(marker)) return true;
        }
        return false;
    }

    static bool ContainsIgnoreRule(ReadOnlySpan<byte> lines, ReadOnlySpan<byte> entry)
    {
        foreach (var range in lines.Split((byte)'\n'))
        {
            if (lines[range].TrimEnd((byte)'\r').SequenceEqual(entry)) return true;
        }
        return false;
    }

    IEnumerable<AiSyncOperation> Of(string kind) => _operations.Where(operation => operation.Kind == kind);

    List<AiManagedFile> RecoverFiles(AiInstallationManifest recorded, AiOwnershipPlan probe, List<string> conflicts, ref int recovered)
    {
        var files = recorded.Files.ToDictionary(file => file.Destination, StringComparer.Ordinal);
        foreach (var operation in Of(FileKind).Where(operation => probe.Previous.Files.Any(file => file.Destination == operation.Path)))
        {
            var state = File.Exists(probe.FilePath(operation.Path)) ? AiCorpusSynchronizer.Hash(probe.ReadFileBytes(operation.Path)) : null;
            if (state != operation.After)
            {
                if (state is not null && state != operation.Before) conflicts.Add(Changed(operation.Path));
                continue;
            }
            if (state is null) files.Remove(operation.Path);
            else files[operation.Path] = new(operation.Source!, operation.Path, state);
            recovered++;
        }
        return [.. files.Values.OrderBy(file => file.Destination, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Drops the recorded skills links that the interrupted run has already replaced on disk: a record inside a skills
    /// path now journaled as a link, and a record whose path now holds the journaled link with another target. This
    /// keeps the recorded paths from being resolved through a link the run created. Nothing on disk is touched.
    /// </summary>
    /// <param name="recorded">The ownership manifest on disk.</param>
    /// <returns>The manifest without the superseded records.</returns>
    AiInstallationManifest RetireNestedUnderJournaledLinks(AiInstallationManifest recorded)
    {
        if (recorded.Integrations is not { Count: > 0 } integrations) return recorded;
        var links = Of(IntegrationKind)
            .Select(operation => operation.Integration!)
            .Where(integration => AiHarnessIntegrations.IsSkillIntegration(integration) && IsJournaledLink(integration))
            .ToArray();
        if (links.Length == 0) return recorded;
        var kept = integrations.Where(integration => !AiHarnessIntegrations.IsSkillIntegration(integration) || !links.Any(link => Supersedes(link, integration))).ToList();
        return kept.Count == integrations.Count ? recorded : recorded with { Integrations = kept };
    }

    bool IsJournaledLink(AiManagedIntegration integration)
    {
        var current = _project;
        var components = integration.Path.Split('/');
        for (var index = 0; index < components.Length - 1; index++)
        {
            current = Path.Combine(current, components[index]);
            if (FileSystemLinks.IsLink(new DirectoryInfo(current))) return false;
        }
        var link = new FileInfo(Path.Combine(current, components[^1]));
        return link.LinkTarget is { } target && string.Equals(target, integration.Target, StringComparison.Ordinal);
    }

    List<AiManagedIntegration> RecoverIntegrations(AiInstallationManifest recorded, AiOwnershipPlan probe, ref int recovered)
    {
        var integrations = (recorded.Integrations ?? []).ToDictionary(integration => integration.Path, StringComparer.Ordinal);
        foreach (var integration in (probe.Previous.Integrations ?? []).Where(probe.Matches))
        {
            // A skills link and the per-skill links inside it never coexist: the recovered layout retires the recorded one.
            foreach (var retired in integrations.Values.Where(other => AiHarnessIntegrations.IsSkillIntegration(other) && AiHarnessIntegrations.IsSkillIntegration(integration) && (Nests(other.Path, integration.Path) || Nests(integration.Path, other.Path))).ToArray())
            {
                integrations.Remove(retired.Path);
            }
            integrations[integration.Path] = integration;
            recovered++;
        }
        return [.. integrations.Values];
    }

    int RecoverMcp(List<AiManagedMcpServer> servers)
    {
        var recovered = 0;
        foreach (var operation in Of(McpKind).Where(operation => operation.After is not null && Current(AiProjectPaths.Within(_project, operation.Path)) == operation.After))
        {
            var members = new AiMcpMembers(_project);
            foreach (var member in operation.Members ?? [])
            {
                if (members.Get(operation.Path, member.Collection, member.Id) is not JsonObject installed) continue;
                servers.RemoveAll(server => server.Path == operation.Path && server.Collection == member.Collection && server.Id == member.Id);
                servers.Add(new(member.Harness, operation.Path, member.Collection, member.Id, installed.DeepClone().AsObject()));
                recovered++;
            }
        }
        return recovered;
    }

    /// <summary>
    /// Reports instruction files changed since the interruption, and undoes a split that never replaced the instructions
    /// so it is planned afresh. The concern files are removed only while the instructions and the source they were
    /// split from are both exactly as journaled; otherwise they may be the only copy and are kept and reported.
    /// </summary>
    /// <param name="probe">The ownership checks to apply to every path.</param>
    /// <param name="conflicts">Receives the paths that need the user's attention.</param>
    void RecoverInstructions(AiOwnershipPlan probe, List<string> conflicts)
    {
        var states = InstructionStates(probe, conflicts);
        if (conflicts.Count > 0 || states.Count < 2 || states[^1].State == states[^1].Operation.After) return;

        var written = states.Where(entry => entry.Operation.Before is null && entry.State is not null).ToList();
        if (written.Count == 0)
        {
            // An empty concerns folder left behind would stop the split from ever being planned again.
            RemoveWhenEmpty(Path.GetDirectoryName(states[0].Path)!);
            return;
        }
        if (!SourceIsIntact() || states[^1].State != states[^1].Operation.Before)
        {
            conflicts.AddRange(written.Select(entry => Orphaned(entry.Operation.Path)));
            return;
        }
        foreach (var entry in written) _files.DeleteFile(entry.Path);
        RemoveWhenEmpty(Path.GetDirectoryName(states[0].Path)!);
    }

    List<(AiSyncOperation Operation, string Path, string? State)> InstructionStates(AiOwnershipPlan probe, List<string> conflicts)
    {
        var states = new List<(AiSyncOperation Operation, string Path, string? State)>();
        foreach (var operation in Of(InstructionsKind))
        {
            var path = Path.Combine(_project, operation.Path);
            probe.BeforeMutation(path, "recover");
            var state = Current(path);
            if (IsNeither(state, operation)) conflicts.Add(Changed(operation.Path));
            states.Add((operation, path, state));
        }
        return states;
    }

    bool SourceIsIntact()
    {
        var source = Of(InstructionsSourceKind).FirstOrDefault();
        return source?.Before is not null && Current(AiProjectPaths.Within(_project, source.Path)) == source.Before;
    }

    void RemoveWhenEmpty(string directory)
    {
        if (_files.DryRun || !Directory.Exists(directory) || Directory.EnumerateFileSystemEntries(directory).Any()) return;
        _files.DeleteDirectory(directory);
    }

    void Lock()
    {
        _files.BeforeJournalLock?.Invoke();
        var path = AiProjectPaths.Within(_project, LockPath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.OpenOrCreate, Access = FileAccess.ReadWrite, Share = FileShare.None };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            _lock = new FileStream(path, options);
        }
        catch (IOException)
        {
            throw new AiMcpConfigurationInvalid($"Another 'cratis ai' synchronization holds {LockPath}. Wait for it to finish, then run again.");
        }
    }

    void Read()
    {
        var path = AiProjectPaths.Within(_project, RelativePath);
        if (!File.Exists(path)) return;
        int version;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            version = root.ValueKind == JsonValueKind.Object && root.TryGetProperty(nameof(AiSyncJournalDocument.Version), out var value) && value.TryGetInt32(out var number) ? number : 0;
            if (version is CurrentVersion or PluginVersion)
            {
                var journalDocument = root.Deserialize<AiSyncJournalDocument>();
                _operations = [.. journalDocument?.Operations ?? []];
                _plugins = journalDocument?.Plugins;
            }
        }
        catch (Exception exception) when (exception is JsonException or ArgumentNullException or InvalidOperationException)
        {
            throw Refused("could not be read");
        }
        if (version is not (CurrentVersion or PluginVersion)) throw Refused($"has version {version}, which this CLI does not understand");
        if (!_operations.TrueForAll(IsWellFormed)) throw Refused("is malformed");
        Pending = true;
    }

    void Save()
    {
        var path = AiProjectPaths.Within(_project, RelativePath);
        _files.CreateDirectoryFor(path);
        _files.WritePrivateTextAtomically(path, JsonSerializer.Serialize(new AiSyncJournalDocument(_plugins is null ? CurrentVersion : PluginVersion, _operations, _plugins), _serializerOptions));
    }
}

/// <summary>The persisted journal.</summary>
/// <param name="Version">The format version; an unknown version is refused, never interpreted.</param>
/// <param name="Operations">The intended changes.</param>
/// <param name="Plugins">The plugins the run installs; omitted when there are none.</param>
sealed record AiSyncJournalDocument(int Version, IReadOnlyList<AiSyncOperation> Operations, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<AiInstalledPlugin>? Plugins = null);

/// <summary>One intended change.</summary>
/// <param name="Kind">What is changed: a managed file, a harness link, a project instructions file, or an MCP client file; or the source the instructions are split from, which is only read.</param>
/// <param name="Path">The managed destination for a file, otherwise the path relative to the project.</param>
/// <param name="Before">The content hash before the change; null when absent.</param>
/// <param name="After">The content hash expected after the change; null when removed or not yet known.</param>
/// <param name="Source">The corpus source of a managed file.</param>
/// <param name="Integration">The harness link to own.</param>
/// <param name="Members">The MCP members to own, by name only.</param>
sealed record AiSyncOperation(string Kind, string Path, string? Before, string? After, string? Source = null, AiManagedIntegration? Integration = null, IReadOnlyList<AiSyncMember>? Members = null);

/// <summary>The identity of an MCP member the run installs; its value is never journaled.</summary>
/// <param name="Harness">The native harness adapter.</param>
/// <param name="Collection">The server collection.</param>
/// <param name="Id">The member name.</param>
sealed record AiSyncMember(string Harness, string Collection, string Id);

/// <summary>What an interrupted run is known to have completed.</summary>
/// <param name="Manifest">The recorded ownership with the completed operations folded in.</param>
/// <param name="Conflicts">Paths that hold neither the content from before the run nor the content it intended.</param>
/// <param name="Recovered">How many completed operations were found.</param>
sealed record AiSyncRecovery(AiInstallationManifest Manifest, IReadOnlyList<string> Conflicts, int Recovered);
