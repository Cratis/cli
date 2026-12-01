// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Templating;

namespace Cratis.Cli.Commands.Run;

internal static class MountedFile
{
    internal static bool IsWithin(string root, string candidate)
    {
        try
        {
            root = NativePath(root);
            candidate = NativePath(candidate);
            if (!File.Exists(candidate)) return false;
            var prefix = Resolve(root, 0).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return Resolve(candidate, 0).StartsWith(prefix, StringComparison.Ordinal);
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    static string NativePath(string path) => path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);

    static string Resolve(string path, int links)
    {
        if (links > 40) throw new IOException("Unresolvable mount");

        // Resolve every component, including the parents of a link's destination.
        var current = Path.GetPathRoot(path)!;
        foreach (var segment in path[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            FileSystemInfo entry = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (!entry.Exists) throw new IOException("Missing mount component");
            if (!FileSystemLinks.IsLink(entry)) continue;
            if (entry.LinkTarget?.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains("..", StringComparer.Ordinal) != false) throw new IOException("Ambiguous mount target");
            var target = entry.ResolveLinkTarget(false) ?? throw new IOException("Unknown mount target");
            current = Resolve(NativePath(target.FullName), links + 1);
        }
        return current;
    }
}
