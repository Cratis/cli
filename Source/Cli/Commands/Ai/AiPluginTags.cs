// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.Commands.Ai;

/// <summary>Resolves plugin ref kinds and finds named refs whose revision change requires acceptance.</summary>
internal static class AiPluginTags
{
    internal const string Tag = "tag";
    internal const string Branch = "branch";

    /// <summary>Gets the tag or branch kind of the checked-out ref, if applicable.</summary>
    /// <param name="plugin">The configured plugin.</param>
    /// <param name="checkout">The plugin's checkout directory.</param>
    /// <returns>The resolved kind, or null when the checkout has no tag or branch.</returns>
    internal static string? ResolveKind(AiPluginReference plugin, string checkout)
    {
        if (plugin.IsLocal || IsCommitPin(plugin.Ref)) return null;
        if (!IsDetached(plugin.Name, checkout)) return Branch;

        // Only a named ref that is not a commit pin identifies a tag when the checkout is detached.
        return plugin.Ref is null ? null : Tag;
    }

    /// <summary>Finds changed revisions of tags or refs that changed kind for unchanged plugin selections.</summary>
    /// <param name="recorded">The plugins recorded in the installation manifest.</param>
    /// <param name="installed">The resolved plugins to install.</param>
    /// <returns>One item per ref that needs acceptance.</returns>
    internal static IReadOnlyList<AiMovedTag> Moved(IReadOnlyList<AiInstalledPlugin>? recorded, IReadOnlyList<AiInstalledPlugin> installed)
    {
        if (recorded is null) return [];

        return [.. from current in installed
            where current.Ref is not null
            let previous = FindRecordedPlugin(recorded, current)
            where previous is not null && RequiresAcceptance(previous, current)
            select new AiMovedTag(previous, current)];
    }

    /// <summary>Checks whether the ref needs acceptance, treating a missing recorded kind as unknown.</summary>
    /// <param name="previous">The previously installed plugin.</param>
    /// <param name="current">The fetched plugin with the same selection.</param>
    /// <returns>Whether the revision changed for an incoming tag or for a known tag replaced by a branch.</returns>
    static bool RequiresAcceptance(AiInstalledPlugin previous, AiInstalledPlugin current) =>
        !string.Equals(previous.Revision, current.Revision, StringComparison.Ordinal) &&
        (current.RefKind == Tag || (current.RefKind, previous.RefKind) == (Branch, Tag));

    static bool IsCommitPin(string? reference) => reference is not null && AiPluginReference.IsCommitHash(reference);

    static bool IsDetached(string name, string checkout)
    {
        using var process = Process.Start(AiCorpusSource.Git(["-C", checkout, "symbolic-ref", "-q", "HEAD"])) ?? throw new InvalidOperationException($"Could not inspect plugin '{name}'.");
        var error = process.StandardError.ReadToEndAsync();
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        error.GetAwaiter().GetResult();

        return process.ExitCode switch
        {
            0 => false,
            1 => true,
            _ => throw new InvalidOperationException($"Could not inspect plugin '{name}'.")
        };
    }

    static AiInstalledPlugin? FindRecordedPlugin(IReadOnlyList<AiInstalledPlugin> recorded, AiInstalledPlugin current) =>
        recorded.FirstOrDefault(entry => entry is not null && (entry.Name, entry.Source, entry.Ref) == (current.Name, current.Source, current.Ref));
}

/// <summary>A plugin ref now pointing to a different commit and either changing kind or remaining a tag.</summary>
/// <param name="Previous">The installed plugin.</param>
/// <param name="Current">The fetched plugin.</param>
internal sealed record AiMovedTag(AiInstalledPlugin Previous, AiInstalledPlugin Current)
{
    /// <summary>Gets the conflict explaining why synchronization stopped.</summary>
    internal string Refusal => (ChangedKind
        ? $"{KindChange} and now points to a different commit."
        : $"Plugin '{Current.Name}' tag '{Current.Ref}' now points to {Current.Revision} instead of the installed {Previous.Revision}.") +
        " Run the command again with `--accept-moved-tags` to take the new content, or pin `ref` to a commit.";

    /// <summary>Gets the warning for accepting the changed ref.</summary>
    internal string Accepted => ChangedKind
        ? $"{KindChange} at a different commit; installed the new content."
        : $"Plugin '{Current.Name}' tag '{Current.Ref}' moved from {Previous.Revision} to {Current.Revision}; installed the new content.";

    bool ChangedKind => (Previous.RefKind, Current.RefKind) == (AiPluginTags.Tag, AiPluginTags.Branch) ||
        (Previous.RefKind, Current.RefKind) == (AiPluginTags.Branch, AiPluginTags.Tag);

    string KindChange => $"Plugin '{Current.Name}' ref '{Current.Ref}' changed from a {Previous.RefKind} to a {Current.RefKind}";
}
