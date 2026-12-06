// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.Commands.Ai;

/// <summary>Reads temporary migration profiles and identifies the ones that apply to the project.</summary>
static class AiMigrationProfiles
{
    internal static bool IsMigration(string id) => id.StartsWith("cratis/migrate/", StringComparison.Ordinal);

    internal static IReadOnlyList<AiMigrationProfile> Find(string corpusPath, string projectPath)
    {
        using var catalog = AiCorpusProfiles.ReadCatalog(corpusPath);
        return Find(catalog, projectPath);
    }

    internal static HashSet<string> Offered(string corpusPath)
    {
        using var catalog = AiCorpusProfiles.ReadCatalog(corpusPath);
        return AiCorpusProfiles.CatalogProfiles(catalog)
            .Select(profile => profile.GetProperty("id").GetString()!)
            .Where(IsMigration)
            .Intersect(AiCorpusSynchronizer.Available(corpusPath).Profiles, StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);
    }

    internal static AiConfiguration DropRetired(string corpusPath, AiConfiguration configuration, List<string> warnings)
    {
        var retired = WarnRetired(corpusPath, configuration.Profiles, warnings);
        return retired.Count == 0 ? configuration : configuration with { Profiles = [.. configuration.Profiles.Where(id => !retired.Contains(id))] };
    }

    internal static HashSet<string> WarnRetired(string corpusPath, IEnumerable<string> profiles, List<string> warnings)
    {
        var retired = profiles.Where(IsMigration).ToHashSet(StringComparer.Ordinal);
        if (retired.Count == 0) return retired;

        retired.ExceptWith(Offered(corpusPath));
        foreach (var id in retired) warnings.Add($"Cratis AI no longer offers migration profile '{id}'; dropping it from the selection.");
        return retired;
    }

    internal static void WriteHint(string format, string corpusPath, string projectPath)
    {
        if (string.Equals(format, OutputFormats.Quiet, StringComparison.Ordinal) || string.Equals(format, OutputFormats.JsonQuiet, StringComparison.Ordinal)) return;
        try
        {
            if (File.Exists(AiCorpusProfiles.CatalogPath(corpusPath)) && Find(corpusPath, projectPath).Any(profile => profile.Relevant))
            {
                Console.Error.WriteLine("Migration guidance is available for this project. Run 'cratis ai migrations list' to see relevant profiles.");
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException)
        {
            // The hint is advisory; it must never change the outcome of the command that produced it.
        }
    }

    static IReadOnlyList<AiMigrationProfile> Find(JsonDocument catalog, string projectPath)
    {
        if (!catalog.RootElement.TryGetProperty("publicProfiles", out var profiles)) return [];

        var migrations = profiles.EnumerateArray().Where(profile => IsMigration(profile.GetProperty("id").GetString()!)).ToArray();
        if (migrations.Length == 0) return [];

        var packages = new Lazy<AiMigrationPackageVersions>(() => new(projectPath));
        return [.. migrations.Select(profile => Describe(profile, packages))];
    }

    static AiMigrationProfile Describe(JsonElement profile, Lazy<AiMigrationPackageVersions> packages)
    {
        var id = profile.GetProperty("id").GetString()!;
        if (!profile.TryGetProperty("migration", out var migration)) return new(id, null, null, null, false);

        var product = migration.TryGetProperty("product", out var name) && name.ValueKind == JsonValueKind.String ? name.GetString() : null;
        if (!TryGetMajor(migration, "from", out var from) || !TryGetMajor(migration, "to", out var to)) return new(id, product, null, null, false);

        var relevant = from < to && migration.TryGetProperty("packages", out var names) &&
            (AiCorpusProfiles.Strings(names, "nuget").Any(name => packages.Value.ContainsNuGet(name, from)) ||
             AiCorpusProfiles.Strings(names, "npm").Any(name => packages.Value.ContainsNpm(name, from)));
        return new(id, product, from, to, relevant);
    }

    static bool TryGetMajor(JsonElement migration, string property, out int major)
    {
        major = 0;
        return migration.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out major);
    }
}
