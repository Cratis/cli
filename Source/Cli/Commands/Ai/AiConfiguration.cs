// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Cratis.Cli.Commands.Ai;

/// <summary>The role of a path component in an ownership route.</summary>
internal enum AiOwnershipPathKind
{
    Ancillary = 0,
    Directory = 1,
    ManagedFile = 2,
    Integration = 3
}

/// <summary>The project-owned selection used to resolve the Cratis AI corpus.</summary>
/// <param name="Harnesses">The harnesses to integrate.</param>
/// <param name="Profiles">The Cratis profiles to resolve.</param>
/// <param name="Languages">The languages used by the repository.</param>
/// <param name="McpServers">Optional project-owned server settings.</param>
/// <param name="Plugins">Optional third-party skill sources.</param>
public sealed record AiConfiguration(IReadOnlyList<string> Harnesses, IReadOnlyList<string> Profiles, IReadOnlyList<string> Languages, IReadOnlyDictionary<string, AiMcpConfiguration>? McpServers = null, IReadOnlyList<AiPluginReference>? Plugins = null)
{
    /// <summary>Gets the current configuration schema version.</summary>
    public const string SchemaVersion = "1.0";
}

/// <summary>A third-party plugin recorded in the installation manifest.</summary>
/// <param name="Name">The configured plugin name.</param>
/// <param name="Source">The configured plugin source.</param>
/// <param name="Ref">The optional Git branch, tag, or full commit hash.</param>
/// <param name="Revision">The resolved source revision.</param>
/// <param name="Skills">The installed skill names.</param>
public sealed record AiInstalledPlugin(string Name, string Source, string? Ref, string Revision, IReadOnlyList<string> Skills)
{
    /// <summary>Gets the resolved Git ref kind (tag or branch), or null if not applicable or not recorded.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RefKind { get; init; }
}

/// <summary>A Cratis-owned file and the bytes installed for it.</summary>
/// <param name="Source">The stable source identity.</param>
/// <param name="Destination">The managed relative path.</param>
/// <param name="Hash">The hash of the installed bytes.</param>
public sealed record AiManagedFile(string Source, string Destination, string Hash);

/// <summary>A harness integration created by Cratis AI.</summary>
/// <param name="Path">The path relative to the consuming repository.</param>
/// <param name="Target">The relative symbolic-link target.</param>
/// <param name="IsDirectory">Whether the target is a directory.</param>
/// <param name="PreserveExisting">Whether an existing user-owned path satisfies the integration without becoming managed.</param>
public sealed record AiManagedIntegration(string Path, string Target, bool IsDirectory, bool PreserveExisting = false);

/// <summary>Metadata used to make synchronization deterministic without claiming user files.</summary>
/// <param name="SourceRevision">The corpus revision used during installation.</param>
/// <param name="Files">The Cratis-managed files.</param>
/// <param name="Integrations">The harness integrations created by Cratis.</param>
/// <param name="McpServers">Owned native server members and their preimages.</param>
/// <param name="UnsupportedMcpServers">Selected servers without an available adapter.</param>
/// <param name="McpExtensions">Native harness extensions providing selected MCP servers.</param>
public sealed record AiInstallationManifest(
    string SourceRevision,
    IReadOnlyList<AiManagedFile> Files,
    IReadOnlyList<AiManagedIntegration>? Integrations = null,
    IReadOnlyList<AiManagedMcpServer>? McpServers = null,
    IReadOnlyList<string>? UnsupportedMcpServers = null,
    IReadOnlyList<string>? McpExtensions = null)
{
    internal const int ByteHashVersion = 2;

    /// <summary>Gets the third-party plugins resolved during synchronization.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<AiInstalledPlugin>? Plugins { get; init; }

    /// <summary>Gets the lowest manifest schema a reader must understand; null means 1.0.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SchemaVersion { get; init; }

    /// <summary>Gets the version of the Cratis CLI that wrote the manifest, if recorded.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WrittenByCli { get; init; }

    /// <summary>Gets the file hash version, or null for older manifests with decoded-text hashes.</summary>
    [JsonInclude]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    internal int? FileHashVersion { get; init; }
}

/// <summary>The recorded ownership and desired corpus selection validated together.</summary>
/// <param name="Previous">The recorded installation.</param>
/// <param name="Desired">The desired corpus files.</param>
/// <param name="Harnesses">The selected harnesses.</param>
internal sealed record AiOwnershipSelection(AiInstallationManifest Previous, AiCorpusAsset[] Desired, IEnumerable<string> Harnesses)
{
    /// <summary>Gets the running CLI version for compatibility diagnostics, or null to use the assembly version.</summary>
    internal string? RunningCliVersion { get; init; }
}

/// <summary>The execution choices for synchronizing a validated corpus selection.</summary>
/// <param name="Force">Whether edited managed files may be replaced.</param>
/// <param name="Operations">The destination operations for this invocation.</param>
/// <param name="WriteOnlyProfiles">Whether synchronization changes only the profile selection in the configuration file.</param>
/// <param name="AcceptMovedTags">Whether to accept new commits when a plugin tag moves or a named ref changes kind.</param>
/// <param name="RunningCliVersion">The running CLI version recorded in the manifest, or null to use the assembly version.</param>
internal sealed record AiCorpusExecution(bool Force, AiFileOperations Operations, bool WriteOnlyProfiles = false, bool AcceptMovedTags = false, string? RunningCliVersion = null);
