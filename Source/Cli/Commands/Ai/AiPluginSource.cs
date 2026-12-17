// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>Opens a project-local plugin or clones a Git plugin into a disposable checkout.</summary>
internal static class AiPluginSource
{
    internal static AiCorpus Fetch(string projectPath, AiPluginReference plugin)
    {
        if (!plugin.IsLocal)
        {
            return new(AiCorpusSource.Download(plugin.Source, Path.Combine(Path.GetTempPath(), "cratis-ai-plugins"), plugin.Ref), true);
        }

        var relative = plugin.Source[2..];
        var path = Path.GetFullPath(Path.Combine(projectPath, relative));
        var underProject = Path.GetRelativePath(projectPath, path);
        if (underProject is "." or ".." || Path.IsPathRooted(underProject) || underProject.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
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

    internal static bool IsLink(FileSystemInfo entry) =>
        entry.LinkTarget is not null || (entry.Exists && entry.Attributes.HasFlag(FileAttributes.ReparsePoint));
}
