// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using NuGet.Versioning;

namespace Cratis.Cli.Commands.Ai;

/// <summary>
/// Keeps older CLIs from destroying data they do not understand. Shipped CLIs from 3.120.0 refuse any manifest
/// file entry with a blank hash and print its destination, so a manifest that records plugins carries such an
/// entry whose destination is an upgrade message. Bump the schema when a future manifest change would make older
/// readers destroy data.
/// </summary>
internal static class AiManifestCompatibility
{
    /// <summary>The manifest schema written when plugins are recorded.</summary>
    internal const string PluginSchemaVersion = "2.0";

    /// <summary>The highest manifest schema major this CLI reads.</summary>
    internal const int SupportedSchemaMajor = 2;

    /// <summary>The source of the guard entry.</summary>
    internal const string GuardSource = "cratis-cli-guard";

    /// <summary>The text older CLIs print. Plain ASCII without characters that JSON serialization escapes.</summary>
    internal const string GuardMessage = "This AI installation uses plugins, which this Cratis CLI version would remove. Run cratis update, then retry";

    /// <summary>Reads a manifest, refusing newer schemas and dropping the guard entry.</summary>
    /// <param name="json">The manifest JSON.</param>
    /// <returns>The manifest, or null when the JSON is the null literal.</returns>
    /// <exception cref="AiMcpConfigurationInvalid">The schema is newer than this CLI reads or unreadable.</exception>
    internal static AiInstallationManifest? Read(string json)
    {
        var manifest = JsonSerializer.Deserialize<AiInstallationManifest>(json);
        if (manifest is null) return null;
        if (manifest.SchemaVersion is { } version)
        {
            var major = version.Split('.')[0];
            if (!int.TryParse(major, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number > SupportedSchemaMajor)
            {
                throw new AiMcpConfigurationInvalid($"This AI installation was written by a newer Cratis CLI (manifest schema {version}; this CLI reads up to {SupportedSchemaMajor}.x). Run 'cratis update', then retry.");
            }
        }

        return manifest.Files is null
            ? manifest
            : manifest with { Files = [.. manifest.Files.Where(file => !IsGuard(file))] };
    }

    /// <summary>
    /// Marks a manifest that records plugins or owns plugin files so older CLIs refuse it, and records the writer version.
    /// Plugin files count on their own: a recovered journal from a CLI without journal plugin metadata adopts them
    /// while the manifest still records no plugins. The previously recorded writer version is kept while the rest of the
    /// manifest is unchanged, so a CLI upgrade alone does not rewrite a committed manifest; this includes a manifest that
    /// never recorded a writer. A manifest that otherwise changes, or that records plugins, records the running version
    /// without build metadata.
    /// </summary>
    /// <param name="manifest">The manifest to write.</param>
    /// <param name="previous">The manifest recorded before this write, if any.</param>
    /// <param name="runningCliVersion">The running CLI version.</param>
    /// <returns>The manifest to serialize.</returns>
    internal static AiInstallationManifest ForWriting(AiInstallationManifest manifest, AiInstallationManifest? previous, string runningCliVersion)
    {
        var recordsPlugins = manifest.Plugins is { Count: > 0 } || manifest.Files.Any(IsPluginFile);
        var marked = Mark(manifest with { WrittenByCli = null }, recordsPlugins);
        var unchanged = previous is not null && !recordsPlugins && Content(Mark(previous with { WrittenByCli = null }, previous.Plugins is { Count: > 0 } || previous.Files.Any(IsPluginFile))) == Content(marked);
        return marked with { WrittenByCli = unchanged ? previous!.WrittenByCli : Normalize(runningCliVersion) };
    }

    /// <summary>Gets upgrade guidance for a rejected manifest written by a newer CLI.</summary>
    /// <param name="writtenByCli">The writer version recorded in the manifest.</param>
    /// <param name="cliVersion">The running CLI version.</param>
    /// <returns>The upgrade guidance, or null if the writer is not known to be newer.</returns>
    internal static string? NewerWriterMessage(string? writtenByCli, string cliVersion)
    {
        if (writtenByCli is null || !SemanticVersion.TryParse(writtenByCli, out var writer) || !SemanticVersion.TryParse(cliVersion, out var running)) return null;

        // Unversioned builds use defaults that say nothing about which manifest features the CLI supports.
        if (running is { Major: 0 or 1, Minor: 0, Patch: 0 } || writer.CompareTo(running) <= 0) return null;

        return $"This AI installation was written by a newer Cratis CLI ({writer.ToNormalizedString()}; this is {running.ToNormalizedString()}). Run 'cratis update', then retry.";
    }

    static AiInstallationManifest Mark(AiInstallationManifest manifest, bool recordsPlugins) => recordsPlugins
        ? manifest with { SchemaVersion = PluginSchemaVersion, Files = [new AiManagedFile(GuardSource, GuardMessage, string.Empty), .. manifest.Files.Where(file => !IsGuard(file))] }
        : manifest with { SchemaVersion = null, Files = [.. manifest.Files.Where(file => !IsGuard(file))] };

    static string Content(AiInstallationManifest manifest) => JsonSerializer.Serialize(manifest);

    static string Normalize(string version) => SemanticVersion.TryParse(version, out var parsed) ? parsed.ToNormalizedString() : version;

    static bool IsPluginFile(AiManagedFile file) => file?.Source?.StartsWith(AiPluginResolver.SourcePrefix, StringComparison.Ordinal) == true && !IsGuard(file);

    static bool IsGuard(AiManagedFile file) => file?.Source == GuardSource && string.IsNullOrEmpty(file.Hash);
}
