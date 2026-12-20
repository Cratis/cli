// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.Commands.Ai;

/// <summary>Finds plugin tags whose checked-out commits differ from the installed revisions.</summary>
internal static class AiPluginTags
{
    /// <summary>Gets whether the configured reference could be a Git tag.</summary>
    /// <param name="plugin">The configured plugin.</param>
    /// <returns>Whether the reference needs to be checked if the revision changed.</returns>
    internal static bool MayMove(AiPluginReference plugin) => !plugin.IsLocal && plugin.Ref is not null && !AiPluginReference.IsCommitHash(plugin.Ref);

    /// <summary>Finds moved tags for unchanged plugin selections.</summary>
    /// <param name="recorded">The plugins recorded in the installation manifest.</param>
    /// <param name="checkouts">The fetched checkouts for the selected plugins.</param>
    /// <param name="installed">The resolved plugin revisions to install.</param>
    /// <returns>One item per moved tag.</returns>
    internal static IReadOnlyList<AiMovedTag> Moved(IReadOnlyList<AiInstalledPlugin>? recorded, IReadOnlyList<(AiPluginReference Plugin, AiCorpus Checkout)> checkouts, IReadOnlyList<AiInstalledPlugin> installed)
    {
        if (recorded is not { Count: > 0 }) return [];

        List<AiMovedTag> moved = [];
        foreach (var (plugin, checkout) in checkouts)
        {
            if (!MayMove(plugin)) continue;
            var previous = FindRecordedPlugin(recorded, plugin);
            if (previous is null) continue;

            var current = installed.Single(entry => string.Equals(entry.Name, plugin.Name, StringComparison.Ordinal));
            if (string.Equals(previous.Revision, current.Revision, StringComparison.Ordinal)) continue;
            if (IsTag(plugin.Name, checkout.Path)) moved.Add(new(plugin.Name, plugin.Ref!, previous.Revision, current.Revision));
        }
        return moved;
    }

    static AiInstalledPlugin? FindRecordedPlugin(IReadOnlyList<AiInstalledPlugin> recorded, AiPluginReference plugin) =>
        recorded.FirstOrDefault(entry => entry is not null &&
            string.Equals(entry.Name, plugin.Name, StringComparison.Ordinal) &&
            string.Equals(entry.Source, plugin.Source, StringComparison.Ordinal) &&
            string.Equals(entry.Ref, plugin.Ref, StringComparison.Ordinal));

    static bool IsTag(string name, string checkout)
    {
        using var process = Process.Start(AiCorpusSource.Git(["-C", checkout, "symbolic-ref", "-q", "HEAD"])) ?? throw new InvalidOperationException($"Could not inspect plugin '{name}'.");
        var error = process.StandardError.ReadToEndAsync();
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        error.GetAwaiter().GetResult();

        // A named ref that is not a commit pin detaches HEAD only when the clone checked out a tag.
        return process.ExitCode switch
        {
            0 => false,
            1 => true,
            _ => throw new InvalidOperationException($"Could not inspect plugin '{name}'.")
        };
    }
}

/// <summary>A plugin tag now pointing to a different commit than the installed one.</summary>
/// <param name="Name">The plugin name.</param>
/// <param name="Ref">The tag name.</param>
/// <param name="PreviousRevision">The installed commit.</param>
/// <param name="CurrentRevision">The commit fetched for the tag.</param>
internal sealed record AiMovedTag(string Name, string Ref, string PreviousRevision, string CurrentRevision)
{
    /// <summary>Gets the conflict explaining why synchronization stopped.</summary>
    internal string Refusal => $"Plugin '{Name}' tag '{Ref}' now points to {CurrentRevision} instead of the installed {PreviousRevision}. Run the command again with `--accept-moved-tags` to take the new content, or pin `ref` to a commit.";

    /// <summary>Gets the warning for accepting the moved tag.</summary>
    internal string Accepted => $"Plugin '{Name}' tag '{Ref}' moved from {PreviousRevision} to {CurrentRevision}; installed the new content.";
}
