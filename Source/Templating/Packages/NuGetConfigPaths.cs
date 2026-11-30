// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Templating.Packages;

/// <summary>
/// Finds NuGet configuration files and checks whether user and machine config paths stay outside the repository.
/// </summary>
static class NuGetConfigPaths
{
    static readonly string[] _repositoryMarkers = [".git", ".hg", ".jj", ".svn"];

    internal enum ConfigLevel
    {
        Repository,
        UserOrMachine
    }

    internal enum CredentialBlock
    {
        None,
        RepositoryConfig,
        Unverifiable
    }

    internal static Discovery Discover(string workingDirectory, string userConfig, string? machineConfig, string? shellWorkingDirectory)
    {
        var logical = GetLogicalPath(workingDirectory);
        var physical = logical is null ? null : ResolvePhysicalPath(logical);
        var shellPath = GetShellPath(shellWorkingDirectory, physical);
        var invocationPaths = new[] { shellPath, logical, physical }.OfType<string>().Distinct().ToArray();
        var scans = invocationPaths.SelectMany(Ancestors).Distinct().Select(ScanDirectory).ToArray();
        var markedRoots = scans.Where(scan => scan.HasRepositoryMarker).Select(scan => scan.Directory).ToArray();
        var resolvedRoots = markedRoots.Select(root => ResolvePhysicalPath(root)).ToArray();
        var roots = invocationPaths.Concat(markedRoots).Concat(resolvedRoots.OfType<string>()).Distinct().ToArray();
        var repositoryFiles = scans.Select(scan => scan.Config).OfType<string>().Select(path => new Candidate(path, ConfigLevel.Repository));
        var trustedFiles = new[] { userConfig, machineConfig }.OfType<string>().Select(path => InspectTrustedPath(path, roots)).ToArray();
        var block = scans.Any(scan => scan.HasConfig) ? CredentialBlock.RepositoryConfig : CredentialBlock.None;
        if (block == CredentialBlock.None && !IsVerified(physical, scans, resolvedRoots, trustedFiles))
        {
            block = CredentialBlock.Unverifiable;
        }

        return new([.. repositoryFiles, .. trustedFiles.Select(file => file.Config).OfType<Candidate>()], block);
    }

    static bool IsVerified(string? physical, DirectoryScan[] scans, string?[] resolvedRoots, TrustedInspection[] trustedFiles) =>
        physical is not null && scans.All(scan => scan.Verified) && resolvedRoots.All(root => root is not null) && trustedFiles.All(file => file.Verified);

    static string? GetShellPath(string? shellWorkingDirectory, string? physical)
    {
        // On Unix the process working directory may already have been resolved. Use the shell's
        // logical spelling only when it resolves to the same directory.
        if (physical is null || shellWorkingDirectory is null || !Path.IsPathFullyQualified(shellWorkingDirectory))
        {
            return null;
        }

        var logical = GetLogicalPath(shellWorkingDirectory);
        return logical is not null && string.Equals(physical, ResolvePhysicalPath(logical), StringComparison.Ordinal) ? logical : null;
    }

    static string? GetLogicalPath(string workingDirectory)
    {
        try
        {
            return Path.GetFullPath(workingDirectory);
        }
        catch (Exception error) when (IsPathFailure(error))
        {
            return null;
        }
    }

    static DirectoryScan ScanDirectory(string directory)
    {
        try
        {
            var entries = Directory.EnumerateFileSystemEntries(directory).ToArray();
            var matches = entries.Where(path => string.Equals(Path.GetFileName(path), "nuget.config", StringComparison.OrdinalIgnoreCase)).ToArray();

            // Preserve the existing source precedence. A match that cannot supply sources still blocks credentials.
            var config = matches.OrderBy(ConfigNamePriority).ThenBy(path => path, StringComparer.Ordinal).FirstOrDefault(HasConfigFileTarget);
            var hasRepositoryMarker = entries.Any(path => _repositoryMarkers.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase));
            return new(directory, config, hasRepositoryMarker, HasConfig: matches.Length > 0, Verified: true);
        }
        catch (Exception error) when (IsPathFailure(error))
        {
            return new(directory, null, HasRepositoryMarker: false, HasConfig: false, Verified: false);
        }
    }

    static bool HasConfigFileTarget(string path) => ResolvePhysicalPath(path) is { } target && File.Exists(target);

    static int ConfigNamePriority(string path) => Path.GetFileName(path) switch
    {
        "nuget.config" => 0,
        "NuGet.config" => 1,
        "NuGet.Config" => 2,
        _ => 3
    };

    static TrustedInspection InspectTrustedPath(string path, string[] roots)
    {
        try
        {
            if (!Path.IsPathFullyQualified(path) || File.GetAttributes(path).HasFlag(FileAttributes.Directory))
            {
                return new(null, Verified: false);
            }
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return new(null, Verified: true);
        }
        catch (Exception error) when (IsPathFailure(error))
        {
            return new(null, Verified: false);
        }

        var resolved = ResolvePhysicalPath(path, component => roots.Any(root => Contains(root, component)));
        return new(new Candidate(resolved ?? path, ConfigLevel.UserOrMachine), Verified: resolved is not null);
    }

    static IEnumerable<string> Ancestors(string path)
    {
        for (var directory = new DirectoryInfo(path); directory is not null; directory = directory.Parent)
        {
            yield return directory.FullName;
        }
    }

    static bool IsPathFailure(Exception error) => error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    static bool Contains(string root, string path)
    {
        // Filesystems may fold case (including mounted volumes) and Unicode normalization independently of the OS.
        // Treat an ambiguous match as inside the repository, even on filesystems that distinguish these spellings.
        var directory = Path.TrimEndingDirectorySeparator(root.Normalize(NormalizationForm.FormC));
        var candidate = Path.TrimEndingDirectorySeparator(path.Normalize(NormalizationForm.FormC));
        return string.Equals(candidate, directory, StringComparison.OrdinalIgnoreCase) ||
            candidate.StartsWith(Path.EndsInDirectorySeparator(directory) ? directory : directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    static string? ResolvePhysicalPath(string path, Func<string, bool>? isRepositoryPath = null)
    {
        try
        {
            var fullPath = Path.GetFullPath(path);
            var remainingLinks = 40;
            return isRepositoryPath?.Invoke(fullPath) == true ? null : Follow(fullPath, Path.GetPathRoot(fullPath)!, isRepositoryPath, ref remainingLinks);
        }
        catch (Exception error) when (IsPathFailure(error))
        {
            // A path that cannot be resolved cannot authorize credential use.
            return null;
        }
    }

    static string? Follow(string path, string directory, Func<string, bool>? isRepositoryPath, ref int remainingLinks)
    {
        if (Path.IsPathFullyQualified(path))
        {
            directory = Path.GetPathRoot(path)!;
            path = path[directory.Length..];
        }
        else if (Path.IsPathRooted(path))
        {
            return null;
        }

        foreach (var part in path.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            var next = Path.GetFullPath(part, directory);
            if (ResolveComponent(next, isRepositoryPath, ref remainingLinks) is not { } resolved)
            {
                return null;
            }
            directory = resolved;
        }
        return directory;
    }

    static string? ResolveComponent(string path, Func<string, bool>? isRepositoryPath, ref int remainingLinks)
    {
        if (isRepositoryPath?.Invoke(path) == true)
        {
            return null;
        }

        if (!File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
        {
            return path;
        }

        return new FileInfo(path).LinkTarget is { } target && --remainingLinks >= 0
            ? Follow(target, Path.GetDirectoryName(path)!, isRepositoryPath, ref remainingLinks)
            : null;
    }

    internal readonly record struct Discovery(IReadOnlyList<Candidate> Files, CredentialBlock Block);

    readonly record struct DirectoryScan(string Directory, string? Config, bool HasRepositoryMarker, bool HasConfig, bool Verified);

    readonly record struct TrustedInspection(Candidate? Config, bool Verified);

    internal sealed record Candidate(string Path, ConfigLevel Level);
}
