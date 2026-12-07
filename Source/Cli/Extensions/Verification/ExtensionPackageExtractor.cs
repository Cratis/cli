// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Formats.Tar;
using System.IO.Compression;

namespace Cratis.Cli.Extensions.Verification;

/// <summary>
/// Lays a fetched package out as the folder it ships as, so a reference and a folder are verified the same way.
/// </summary>
public static class ExtensionPackageExtractor
{
    /// <summary>
    /// Extracts a package into a folder. An OCI artifact's files are the ones under <c language="text">extension/</c> in its layers; an npm package's are the ones under <c language="text">package/</c> in its tarball.
    /// Entries with ambiguous names or duplicate destinations are refused.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <param name="destination">The folder to extract into.</param>
    /// <exception cref="InvalidDataException">An entry is ambiguous, duplicated, or outside the package.</exception>
    public static void Extract(RegistryPackage package, string destination)
    {
        Directory.CreateDirectory(destination);
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in package.Parts)
        {
            if (package.Kind == ExtensionPackageKind.Oci && part.Name == ExtensionVerifier.ContractFile)
            {
                var target = Path.GetFullPath(Path.Combine(destination, part.Name));
                RequireUniqueTarget(targets, target, part.Name);
                File.WriteAllBytes(target, part.Content);
            }
            else if (package.Kind == ExtensionPackageKind.Oci && part.MediaType.Contains("tar", StringComparison.OrdinalIgnoreCase))
            {
                ExtractTar(part.Content, "extension/", destination, targets);
            }
            else if (package.Kind == ExtensionPackageKind.Npm && part.Name == NpmExtensionRegistry.TarballPart)
            {
                ExtractTar(part.Content, "package/", destination, targets);
            }
        }
    }

    static void ExtractTar(byte[] content, string prefix, string destination, HashSet<string> targets)
    {
        using var raw = new MemoryStream(content);
        using var stream = content.Length > 2 && content[0] == 0x1f && content[1] == 0x8b ? new GZipStream(raw, CompressionMode.Decompress) : (Stream)raw;
        using var reader = new TarReader(stream);
        var root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
        while (reader.GetNextEntry() is { } entry)
        {
            var name = UnambiguousName(entry.Name);
            if (entry.DataStream is null || !name.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var target = Path.GetFullPath(Path.Combine(destination, name[prefix.Length..]));
            if (!target.StartsWith(root, StringComparison.Ordinal)) throw new InvalidDataException($"The package holds '{entry.Name}', which is outside the package.");
            RequireUniqueTarget(targets, target, entry.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var file = File.Create(target);
            entry.DataStream.CopyTo(file);
        }
    }

    static string UnambiguousName(string entryName)
    {
        var name = entryName.TrimStart('/');
        while (name.StartsWith("./", StringComparison.Ordinal))
        {
            name = name[2..].TrimStart('/');
        }

        if (name.Split('/').Any(segment => string.Equals(segment, ".", StringComparison.Ordinal) || string.Equals(segment, "..", StringComparison.Ordinal)))
        {
            throw new InvalidDataException($"The package holds '{entryName}', which is ambiguous.");
        }

        return name;
    }

    static void RequireUniqueTarget(HashSet<string> targets, string target, string name)
    {
        if (!targets.Add(target)) throw new InvalidDataException($"The package holds '{name}' more than once.");
    }
}
