// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.Commands.Ai;

/// <summary>Opens a project-local plugin or clones a Git plugin into a disposable checkout.</summary>
internal static class AiPluginSource
{
    internal static AiCorpus Fetch(string projectPath, AiPluginReference plugin)
    {
        if (!plugin.IsLocal)
        {
            return new(AiCorpusSource.Download(plugin.Source, plugin.Ref, plugin: true), true);
        }

        var relative = plugin.Source[2..];
        var path = Path.GetFullPath(Path.Combine(projectPath, relative));
        var underProject = Path.GetRelativePath(projectPath, path);
        if (string.Equals(underProject, ".", StringComparison.Ordinal) || string.Equals(underProject, "..", StringComparison.Ordinal) || Path.IsPathRooted(underProject) || underProject.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
        {
            throw new AiMcpConfigurationInvalid($"Plugin '{plugin.Name}' must use a folder below the project root.");
        }

        var directory = new DirectoryInfo(projectPath);
        foreach (var segment in relative.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            directory = new(Path.Combine(directory.FullName, segment));
            if (IsLink(directory)) throw new AiMcpConfigurationInvalid($"Plugin '{plugin.Name}' uses a linked source folder.");
        }
        if (!Directory.Exists(path)) throw new AiMcpConfigurationInvalid($"Plugin '{plugin.Name}' source folder does not exist.");
        return new(path, false);
    }

    /// <summary>
    /// Lists checkout entries that Git stores as links. With core.symlinks=false Git checks link blobs out as regular files; they are still not skill files.
    /// </summary>
    /// <param name="checkout">The plugin checkout folder.</param>
    /// <param name="plugin">The plugin reference.</param>
    /// <returns>The relative paths of link entries.</returns>
    /// <exception cref="InvalidOperationException">Git could not list the checkout entries.</exception>
    internal static HashSet<string> CheckoutLinks(string checkout, AiPluginReference plugin)
    {
        HashSet<string> links = [with(StringComparer.OrdinalIgnoreCase)];
        if (plugin.IsLocal) return links;

        var start = new ProcessStartInfo("git")
        {
            ArgumentList = { "-C", checkout, "ls-files", "--stage", "-z" },
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Could not inspect plugin '{plugin.Name}'.");
        var error = process.StandardError.ReadToEndAsync();
        var index = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        error.GetAwaiter().GetResult();
        if (process.ExitCode != 0) throw new InvalidOperationException($"Could not inspect plugin '{plugin.Name}'.");
        foreach (var entry in index.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!entry.StartsWith("120000 ", StringComparison.Ordinal)) continue;
            var separator = entry.IndexOf('\t');
            if (separator >= 0) links.Add(Path.GetFullPath(entry[(separator + 1)..], checkout));
        }
        return links;
    }

    internal static bool IsLink(FileSystemInfo entry)
    {
        if (entry.LinkTarget is not null) return true;
        var attributes = entry.Attributes;
        return attributes != (FileAttributes)(-1) && attributes.HasFlag(FileAttributes.ReparsePoint);
    }
}
