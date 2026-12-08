// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.Commands.New;

/// <summary>
/// Decides which top-level entries of a non-empty folder do not stop <c language="text">cratis new</c> from scaffolding into it
/// without <c language="text">--force</c>: git and licensing files, and whatever an existing Cratis AI install put there.
/// </summary>
internal static class NewExistingEntries
{
    static readonly HashSet<string> _always =
    [
        with(StringComparer.Ordinal),
        ".git", ".gitignore", ".gitattributes", "README.md", "LICENSE", "LICENSE.md", ".DS_Store"
    ];

    /// <summary>
    /// Creates the predicate for a folder.
    /// </summary>
    /// <param name="outputRoot">The folder being scaffolded into.</param>
    /// <param name="entry">A top-level entry name in it.</param>
    /// <returns>Whether the entry is admitted.</returns>
    internal static bool Admits(string outputRoot, string entry)
    {
        var installed = File.Exists(Path.Combine(outputRoot, ".cratis", "ai.json"));
        var managed = installed ? ManagedTopLevelEntries(outputRoot) : [];
        return _always.Contains(entry)
            || (installed && string.Equals(entry, ".cratis", StringComparison.Ordinal) && IsOnlyTheAiInstall(outputRoot))
            || managed.Contains(entry);
    }

    static bool IsOnlyTheAiInstall(string outputRoot) =>
        Directory.EnumerateFileSystemEntries(Path.Combine(outputRoot, ".cratis"))
            .Select(Path.GetFileName)
            .All(name => string.Equals(name, "ai.json", StringComparison.Ordinal) || string.Equals(name, "ai.manifest.json", StringComparison.Ordinal) || string.Equals(name, "ai", StringComparison.Ordinal));

    static HashSet<string> ManagedTopLevelEntries(string outputRoot)
    {
        var entries = new HashSet<string>(StringComparer.Ordinal);
        var manifest = Path.Combine(outputRoot, ".cratis", "ai.manifest.json");
        if (!File.Exists(manifest)) return entries;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(manifest));
            foreach (var property in document.RootElement.EnumerateObject().Where(property => property.Value.ValueKind == JsonValueKind.Array))
            {
                foreach (var item in property.Value.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object))
                {
                    var path = item.EnumerateObject().FirstOrDefault(field => string.Equals(field.Name, "path", StringComparison.OrdinalIgnoreCase) && field.Value.ValueKind == JsonValueKind.String);
                    if (path.Value.ValueKind == JsonValueKind.String) entries.Add(path.Value.GetString()!.Replace('\\', '/').Split('/')[0]);
                }
            }
        }
        catch (JsonException)
        {
            // An unreadable manifest admits nothing beyond the fixed names.
        }

        return entries;
    }
}
