// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>Removes the directories that removing Cratis-managed files and links left empty.</summary>
internal static class AiEmptyDirectories
{
    /// <summary>
    /// Removes each directory above a removed path that is now empty, stopping at the first one that still holds
    /// anything. Only directories that held a removed path are considered, so nothing outside the managed corpus
    /// and the harness link directories is touched. Top-level directories such as .cratis, .claude or .opencode are
    /// never removed, since they may predate the install or belong to the user.
    /// </summary>
    /// <param name="project">The project root.</param>
    /// <param name="removed">The removed files and links, relative to the project.</param>
    /// <param name="operations">The guarded file operations.</param>
    /// <param name="warnings">The warnings to return to the caller.</param>
    internal static void Prune(string project, IEnumerable<string> removed, AiFileOperations operations, List<string> warnings)
    {
        // A dry run removed nothing, so nothing became empty.
        if (operations.DryRun) return;
        foreach (var path in removed)
        {
            var directory = Parent(path);
            try
            {
                while (directory is not null && CanPrune(project, directory))
                {
                    operations.DeleteDirectory(Path.Combine(project, directory));
                    directory = Parent(directory);
                }
            }
            catch (AiMcpConfigurationInvalid)
            {
                warnings.Add($"Skipped pruning '{directory}' because its ownership could not be verified.");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Pruning is opportunistic; a failed cleanup must not stop synchronization.
            }
        }
    }

    static string? Parent(string path)
    {
        var separator = path.LastIndexOf('/');
        if (separator < 0) return null;
        var parent = path[..separator];
        return parent.Contains('/') ? parent : null;
    }

    static bool CanPrune(string project, string directory)
    {
        if (AiProjectInstructions.IsProjectOwned(directory) || AiHarnessIntegrations.IsSkillsPath(directory)) return false;
        var info = new DirectoryInfo(Path.Combine(project, directory));
        return info.Exists && info.LinkTarget is null && !info.EnumerateFileSystemInfos().Any();
    }
}
