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

    internal static Discovery Discover(string workingDirectory, string userConfig, string? machineConfig, string? shellWorkingDirectory)
    {
        var logical = GetLogicalPath(workingDirectory);
        var physical = logical is null ? null : ResolvePhysicalPath(logical);
        var shellPath = GetShellPath(shellWorkingDirectory, physical);
        var invocationPaths = new[] { shellPath, logical, physical }.OfType<string>().Distinct().ToArray();
        var scans = invocationPaths.SelectMany(Ancestors).Distinct().Select(ScanDirectory).ToArray();
        var roots = invocationPaths.Concat(scans.Where(scan => scan.HasRepositoryMarker).Select(scan => scan.Directory)).Distinct().ToArray();
        var repositoryFiles = scans.Select(scan => scan.Config).OfType<string>().Select(path => new Candidate(path, Trusted: false, ReadCredentials: false));
        var userAndMachineFiles = new[] { userConfig, machineConfig }.OfType<string>()
            .Where(path => Path.IsPathFullyQualified(path) && File.Exists(path))
            .Select(path => Classify(path, roots));

        return new([.. repositoryFiles, .. userAndMachineFiles], physical is not null && scans.All(scan => scan.AllowsCredentials));
    }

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
            return new(directory, config, hasRepositoryMarker, AllowsCredentials: matches.Length == 0);
        }
        catch (Exception error) when (IsPathFailure(error))
        {
            return new(directory, null, HasRepositoryMarker: false, AllowsCredentials: false);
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

    static Candidate Classify(string path, string[] roots)
    {
        var boundary = new RepositoryBoundary(roots);
        var resolved = ResolvePhysicalPath(path, boundary.ContainsComponent);
        return new(resolved ?? path, Trusted: resolved is not null, boundary.Crossed);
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

    internal readonly record struct Discovery(IReadOnlyList<Candidate> Files, bool CanAuthenticate);

    internal readonly record struct Candidate(string Path, bool Trusted, bool InsideCheckout = false, bool ReadCredentials = true);

    readonly record struct DirectoryScan(string Directory, string? Config, bool HasRepositoryMarker, bool AllowsCredentials);

    sealed class RepositoryBoundary(string[] roots)
    {
        internal bool Crossed { get; private set; }

        internal bool ContainsComponent(string component) => Crossed = roots.Any(root => Contains(root, component));
    }
}
