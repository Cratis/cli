// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Templating.Packages;

/// <summary>
/// Finds NuGet configuration files and checks whether user and machine config paths stay outside the repository.
/// </summary>
static class NuGetConfigPaths
{
    internal static IEnumerable<Candidate> Discover(string workingDirectory, string userConfig, string? machineConfig)
    {
        var logical = Path.GetFullPath(workingDirectory);
        var physical = ResolvePhysicalPath(logical);
        var invocationPaths = new[] { logical, physical }.OfType<string>().Distinct().ToArray();
        foreach (var directory in invocationPaths.SelectMany(Ancestors).Distinct())
        {
            foreach (var name in new[] { "nuget.config", "NuGet.Config" })
            {
                var path = Path.Combine(directory, name);
                if (File.Exists(path))
                {
                    yield return new(path, Trusted: false);
                }
            }
        }

        var roots = invocationPaths.Concat(invocationPaths.SelectMany(Ancestors).Where(HasGitMarker)).Distinct().ToArray();
        bool IsRepositoryPath(string path) => roots.Any(root => Contains(root, path));
        foreach (var path in new[] { userConfig, machineConfig }.OfType<string>().Where(File.Exists))
        {
            var resolved = physical is not null && Path.IsPathFullyQualified(path) ? ResolvePhysicalPath(path, IsRepositoryPath) : null;
            yield return new(resolved ?? path, Trusted: resolved is not null);
        }
    }

    static IEnumerable<string> Ancestors(string path)
    {
        for (var directory = new DirectoryInfo(path); directory is not null; directory = directory.Parent)
        {
            yield return directory.FullName;
        }
    }

    static bool HasGitMarker(string directory)
    {
        var marker = Path.Combine(directory, ".git");
        return Directory.Exists(marker) || File.Exists(marker);
    }

    static bool Contains(string root, string path)
    {
        var relative = Path.GetRelativePath(root, path);
        return !Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal);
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

    internal readonly record struct Candidate(string Path, bool Trusted);
}
