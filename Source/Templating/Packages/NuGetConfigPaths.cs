// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Templating.Packages;

/// <summary>
/// Finds NuGet configuration files and checks whether user and machine config paths stay outside the repository.
/// </summary>
static class NuGetConfigPaths
{
    static readonly string[] _configNames = ["nuget.config", "NuGet.config", "NuGet.Config"];
    static readonly string[] _repositoryMarkers = [".git", ".hg", ".jj", ".svn"];

    internal static IEnumerable<Candidate> Discover(string workingDirectory, string userConfig, string? machineConfig)
    {
        var logical = Path.GetFullPath(workingDirectory);
        var physical = ResolvePhysicalPath(logical);
        var invocationPaths = new[] { logical, physical }.OfType<string>().Distinct().ToArray();
        foreach (var directory in invocationPaths.SelectMany(Ancestors).Distinct())
        {
            var path = _configNames
                .Select(name => Path.Combine(directory, name))
                .FirstOrDefault(File.Exists);
            if (path is not null)
            {
                yield return new(path, Trusted: false);
            }
        }

        var roots = invocationPaths.Concat(invocationPaths.SelectMany(Ancestors).Where(HasRepositoryMarker)).Distinct().ToArray();
        foreach (var path in new[] { userConfig, machineConfig }.OfType<string>().Where(path => Path.IsPathFullyQualified(path) && File.Exists(path)))
        {
            yield return Classify(path, physical is not null, roots);
        }
    }

    static Candidate Classify(string path, bool invocationResolved, string[] roots)
    {
        var boundary = new RepositoryBoundary(roots);
        var resolved = ResolvePhysicalPath(path, boundary.ContainsComponent);
        return new(resolved ?? path, Trusted: invocationResolved && resolved is not null, boundary.Crossed);
    }

    static IEnumerable<string> Ancestors(string path)
    {
        for (var directory = new DirectoryInfo(path); directory is not null; directory = directory.Parent)
        {
            yield return directory.FullName;
        }
    }

    static bool HasRepositoryMarker(string directory) => _repositoryMarkers
        .Select(marker => Path.Combine(directory, marker))
        .Any(marker => Directory.Exists(marker) || File.Exists(marker));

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
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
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

        var entry = new FileInfo(path);
        if (entry.LinkTarget is { } target)
        {
            return --remainingLinks < 0 ? null : Follow(target, Path.GetDirectoryName(path)!, isRepositoryPath, ref remainingLinks);
        }

        return IsUnresolvedReparsePoint(entry) ? null : path;
    }

    static bool IsUnresolvedReparsePoint(FileInfo entry) =>
        (entry.Exists || Directory.Exists(entry.FullName)) && entry.Attributes.HasFlag(FileAttributes.ReparsePoint);

    internal readonly record struct Candidate(string Path, bool Trusted, bool InsideCheckout = false);

    sealed class RepositoryBoundary(string[] roots)
    {
        internal bool Crossed { get; private set; }

        internal bool ContainsComponent(string component) => Crossed = roots.Any(root => Contains(root, component));
    }
}
