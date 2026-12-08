// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Cli.Commands.Ai;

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
        var managed = installed ? ManagedPaths(outputRoot) : [];
        return _always.Contains(entry)
            || (installed && string.Equals(entry, ".cratis", StringComparison.Ordinal) && IsOnlyTheAiInstall(outputRoot))
            || IsOwned(outputRoot, entry, managed);
    }

    /// <summary>
    /// A path is owned when the manifest lists it exactly and it is still the kind the manifest recorded: a link
    /// that is still a link, a file that is still a file. A real folder the manifest does not list is
    /// admitted only when everything inside it is owned, so a user file never rides in with a managed link.
    /// </summary>
    /// <param name="outputRoot">The folder being scaffolded into.</param>
    /// <param name="relative">A path relative to it, with forward slashes.</param>
    /// <param name="managed">The paths the AI manifest owns, each with whether the manifest recorded it as a link.</param>
    /// <returns>Whether the path is owned, or a real folder holding only owned entries.</returns>
    static bool IsOwned(string outputRoot, string relative, Dictionary<string, bool> managed)
    {
        var full = Path.Combine(outputRoot, relative);
        if (managed.TryGetValue(relative, out var isLink))
        {
            var info = new FileInfo(full);
            return isLink ? info.LinkTarget is not null : info.LinkTarget is null && File.Exists(full);
        }

        if (!Directory.Exists(full) || new DirectoryInfo(full).LinkTarget is not null) return false;
        return Directory.EnumerateFileSystemEntries(full)
            .Select(Path.GetFileName)
            .All(name => name is not null && IsOwned(outputRoot, $"{relative}/{name}", managed));
    }

    static bool IsOnlyTheAiInstall(string outputRoot) =>
        Directory.EnumerateFileSystemEntries(Path.Combine(outputRoot, ".cratis"))
            .Select(Path.GetFileName)
            .All(name => name is not null && AiInstallLayout.CratisFolderEntries.Contains(name));

    static Dictionary<string, bool> ManagedPaths(string outputRoot)
    {
        var entries = new Dictionary<string, bool>(StringComparer.Ordinal);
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
                    if (path.Value.ValueKind == JsonValueKind.String) entries[path.Value.GetString()!.Replace('\\', '/').Trim('/')] = item.EnumerateObject().Any(field => string.Equals(field.Name, "target", StringComparison.OrdinalIgnoreCase));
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
