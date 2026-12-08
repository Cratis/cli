// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using Cratis.Stage.Contracts.Rendering;
using Cratis.Templating;

namespace Cratis.Cli.Commands.Render.Publication;

internal static class ArtifactPublicationStorage
{
    public const string ControlDirectoryName = ".cratis-render";
    public const string ManifestFileName = ".cratis-render.json";
    public const string JournalFileName = "journal.json";
    public const string StagingDirectoryName = "staging";
    public const string BackupDirectoryName = "backup";
    const string TemporarySuffix = ".tmp";
    const string LegacyTemporarySuffix = ".new";

    static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    public static string ManifestPath(string destination) => Path.Combine(destination, ManifestFileName);
    public static string ControlPath(string destination) => Path.Combine(destination, ControlDirectoryName);
    public static string JournalPath(string destination) => Path.Combine(ControlPath(destination), JournalFileName);
    public static string StagingPath(string destination, string relativePath) => PathFor(Path.Combine(ControlPath(destination), StagingDirectoryName), relativePath);
    public static string BackupPath(string destination, string relativePath) => PathFor(Path.Combine(ControlPath(destination), BackupDirectoryName), relativePath);
    public static string ArtifactPath(string destination, string relativePath) => PathFor(destination, relativePath);
    public static bool HasPendingRecovery(string destination) =>
        File.Exists(JournalPath(destination)) || Directory.Exists(ControlPath(destination));

    public static string? ReadManifestJson(string destination) =>
        File.Exists(ManifestPath(destination)) ? File.ReadAllText(ManifestPath(destination)) : null;

    public static ArtifactManifest? ReadManifest(string destination) =>
        ReadManifestJson(destination) is { } json ? Deserialize<ArtifactManifest>(json, "ownership manifest") : null;

    public static ArtifactPublicationJournal? ReadJournal(string destination) =>
        File.Exists(JournalPath(destination))
            ? Deserialize<ArtifactPublicationJournal>(File.ReadAllText(JournalPath(destination)), "publication journal")
            : null;

    public static string DecodeManifest(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    public static ArtifactManifest ParseManifest(string json) => Deserialize<ArtifactManifest>(json, "ownership manifest");

    public static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    /// <summary>
    /// Hashes a text file the way Stage hashes planned text: SHA-256 of its LF-normalized UTF-8 text.
    /// </summary>
    /// <param name="relativePath">The destination-relative path the hash is for.</param>
    /// <param name="path">The file to hash.</param>
    /// <returns>The lowercase hash.</returns>
    public static string TextHash(string relativePath, string path) =>
        PlannedArtifact.CreateText(relativePath, File.ReadAllText(path)).Sha256;

    public static string Serialize<T>(T value) => $"{JsonSerializer.Serialize(value, _jsonOptions)}\n";

    public static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    public static void WriteControlFile(string destination, string path, string content) =>
        WriteControlFile(destination, path, new UTF8Encoding(false).GetBytes(content));

    public static void WriteControlFile(string destination, string path, ReadOnlySpan<byte> bytes)
    {
        EnsureControlDirectory(destination);
        WriteDurable(path, bytes);
    }

    public static void EnsureControlDirectory(string destination)
    {
        var control = ControlPath(destination);
        Directory.CreateDirectory(control);

        // Write directly: even a temporary ignore file would leave control state visible to Git.
        File.WriteAllText(Path.Combine(control, ".gitignore"), "*\n", new UTF8Encoding(false));
    }

    public static void WriteDurable(string path, string content) =>
        WriteDurable(path, new UTF8Encoding(false).GetBytes(content));

    public static void WriteDurable(string path, ReadOnlySpan<byte> bytes, bool overwrite = true)
    {
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);

        // An exclusive, randomly named sibling: a file that already exists next to the target is never touched.
        var temporary = Path.Combine(directory, $"{Path.GetFileName(path)}.{Guid.NewGuid():N}{TemporarySuffix}");
        var created = false;
        try
        {
            using (var stream = new FileStream(
                       temporary,
                       FileMode.CreateNew,
                       FileAccess.Write,
                       FileShare.None,
                       4096,
                       FileOptions.WriteThrough))
            {
                created = true;
                stream.Write(bytes);
                stream.Flush(true);
            }

            File.Move(temporary, path, overwrite);
            created = false;
        }
        finally
        {
            if (created)
            {
                File.Delete(temporary);
            }
        }
    }

    public static void CopyAtomic(string source, string destination) =>
        WriteDurable(destination, File.ReadAllBytes(source));

    /// <summary>
    /// Creates the control directory holding the journal. The directory is prepared in an exclusively owned sibling and
    /// published with one rename, so the control path is only ever created by this transaction and never adopted.
    /// </summary>
    /// <param name="destination">The publication destination.</param>
    /// <param name="journalJson">The serialized journal that names every path the transaction may stage.</param>
    /// <exception cref="UnsafeArtifactPublication">A control directory already exists.</exception>
    public static void CreateControlDirectory(string destination, string journalJson)
    {
        var control = ControlPath(destination);
        if (Directory.Exists(control) || File.Exists(control) || IsExistingLink(control))
        {
            throw new UnsafeArtifactPublication("A .cratis-render control directory already exists and was not created by this publication.");
        }

        Directory.CreateDirectory(destination);
        var sibling = Path.Combine(destination, $"{ControlDirectoryName}.{Guid.NewGuid():N}{TemporarySuffix}");
        Directory.CreateDirectory(sibling);
        try
        {
            File.WriteAllText(Path.Combine(sibling, ".gitignore"), "*\n", new UTF8Encoding(false));
            WriteDurable(Path.Combine(sibling, JournalFileName), journalJson);
            Directory.Move(sibling, control);
        }
        finally
        {
            if (Directory.Exists(sibling))
            {
                Directory.Delete(sibling, true);
            }
        }
    }

    /// <summary>
    /// Removes the control directory, but only the entries the journal identifies. Anything else refuses the removal untouched.
    /// </summary>
    /// <param name="destination">The publication destination.</param>
    /// <param name="journal">The journal identifying the transaction's entries, or null when only the ignore file is identified.</param>
    public static void Cleanup(string destination, ArtifactPublicationJournal? journal)
    {
        var verified = VerifyControl(destination, journal);
        if (verified is null)
        {
            return;
        }

        var (control, files, directories) = verified.Value;

        foreach (var file in files)
        {
            File.Delete(file);
        }

        foreach (var directory in directories.OrderByDescending(_ => _.Length))
        {
            Directory.Delete(directory);
        }

        Directory.Delete(control);
    }

    /// <summary>
    /// Checks that every entry in the control directory is identified by the journal, without changing anything.
    /// </summary>
    /// <param name="destination">The publication destination.</param>
    /// <param name="journal">The journal identifying the transaction's entries, or null when only the ignore file is identified.</param>
    /// <returns>The control directory with its identified files and directories, or null when there is no control directory.</returns>
    /// <exception cref="UnsafeArtifactPublication">The control directory is a link or holds an entry the journal does not identify.</exception>
    public static (string Control, List<string> Files, List<string> Directories)? VerifyControl(string destination, ArtifactPublicationJournal? journal)
    {
        var control = ControlPath(destination);
        if (!Directory.Exists(control))
        {
            return null;
        }

        if (IsExistingLink(control))
        {
            throw new UnsafeArtifactPublication($"Publication path '{control}' is a symbolic link or reparse point.");
        }

        // Matching is case-insensitive: on a case-insensitive file system, folders that differ only in case share one directory.
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Path.Combine(control, ".gitignore"),
            JournalPath(destination)
        };
        foreach (var operation in journal?.Operations ?? [])
        {
            if (operation.Kind == ArtifactOperationKind.Write)
            {
                known.Add(StagingPath(destination, operation.Path));
            }

            if (operation.HadPrevious)
            {
                known.Add(BackupPath(destination, operation.Path));
            }
        }

        var prefix = $"{Path.GetFullPath(control)}{Path.DirectorySeparatorChar}";
        if (known.Any(_ => !Path.GetFullPath(_).StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            throw new UnsafeArtifactPublication("The publication journal names a path outside the control directory.");
        }

        var roots = new[] { StagingDirectoryName, BackupDirectoryName }.Select(_ => Path.Combine(control, _)).ToArray();
        var files = new List<string>();
        var directories = new List<string>();
        foreach (var entry in Directory.EnumerateFileSystemEntries(control, "*", SearchOption.AllDirectories))
        {
            var isDirectory = Directory.Exists(entry);
            var identified = !IsExistingLink(entry) && (isDirectory
                ? roots.Contains(entry, StringComparer.OrdinalIgnoreCase) || known.Any(_ => _.StartsWith($"{entry}{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                : known.Contains(entry) || IsOwnTemporary(entry, known, journal is not null));
            if (!identified)
            {
                throw new UnsafeArtifactPublication($"The .cratis-render control directory at '{control}' holds entries no publication journal identifies (first: '{Path.GetRelativePath(control, entry)}'). Nothing was changed; check its contents, then remove the directory to continue.");
            }

            (isDirectory ? directories : files).Add(entry);
        }

        return (control, files, directories);
    }

    public static void EnsureSafePath(string destination, string relativePath)
    {
        var reason = SafePathRefusal(destination, relativePath);
        if (reason is not null)
        {
            throw new UnsafeArtifactPublication(reason);
        }
    }

    public static string? SafePathRefusal(string destination, string relativePath)
    {
        var root = Path.GetFullPath(destination);
        var resolved = ArtifactPath(root, relativePath);
        if (!resolved.StartsWith($"{root}{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
        {
            return $"Artifact path '{relativePath}' escapes the destination.";
        }

        if (IsExistingLink(root))
        {
            return $"Publication path '{root}' is a symbolic link or reparse point.";
        }
        var current = root;
        foreach (var segment in relativePath.Replace('\\', '/').Split('/'))
        {
            current = Path.Combine(current, segment);
            if (IsExistingLink(current))
            {
                return $"Publication path '{current}' is a symbolic link or reparse point.";
            }
        }

        return null;
    }

    static bool IsOwnTemporary(string entry, HashSet<string> known, bool hasJournal)
    {
        var name = Path.GetFileName(entry);

        // An earlier CLI wrote through a deterministic '<file>.new' that a crash could leave behind.
        if (hasJournal && name.EndsWith(LegacyTemporarySuffix, StringComparison.Ordinal) &&
            known.Contains(entry[..^LegacyTemporarySuffix.Length]))
        {
            return true;
        }

        if (!name.EndsWith(TemporarySuffix, StringComparison.Ordinal) || name.Length < 34 + TemporarySuffix.Length - 1)
        {
            return false;
        }

        var stem = name[..^TemporarySuffix.Length];
        var token = stem[^32..];
        return stem[^33] == '.' &&
            token.All(Uri.IsHexDigit) &&
            known.Contains(Path.Combine(Path.GetDirectoryName(entry)!, stem[..^33]));
    }

    static string PathFor(string root, string relativePath) =>
        Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));

    static T Deserialize<T>(string json, string subject)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, _jsonOptions) ??
                throw new UnsafeArtifactPublication($"The {subject} is empty.");
        }
        catch (JsonException exception)
        {
            throw new UnsafeArtifactPublication($"The {subject} is malformed: {exception.Message}");
        }
    }

    static bool IsExistingLink(string path) => FileSystemLinks.IsLink(path);
}
