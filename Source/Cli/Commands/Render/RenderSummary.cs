// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.Commands.Render;

/// <summary>
/// Writes the opt-in concise text view of a render check or publication.
/// </summary>
static class RenderSummary
{
    const int HashLength = 12;

    /// <summary>
    /// Determines whether the concise view replaces the auto, plain and table text output.
    /// </summary>
    /// <param name="settings">The render settings.</param>
    /// <returns>True when the concise view was requested and neither quiet nor an explicit JSON format takes precedence.</returns>
    public static bool Applies(RenderSettings settings) =>
        settings.Summary &&
        !settings.Quiet &&
        !string.Equals(settings.Output, OutputFormats.Json, StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(settings.Output, OutputFormats.JsonCompact, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Writes the concise result of a read-only check: counts, then every row that is not unchanged.
    /// </summary>
    /// <param name="destination">The destination directory.</param>
    /// <param name="artifacts">The number of planned artifacts.</param>
    /// <param name="checkedPublication">The check outcome.</param>
    /// <param name="verbose">Whether to add before/after hashes and semantic sources to each row.</param>
    public static void WriteCheck(string destination, int artifacts, ArtifactPublicationCheckResult checkedPublication, bool verbose)
    {
        AnsiConsole.WriteLine(destination);
        AnsiConsole.WriteLine($"Check: {checkedPublication.Written} write(s), {checkedPublication.Removed} deletion(s), {checkedPublication.Unchanged} unchanged of {artifacts} artifact(s), {checkedPublication.Refused} refusal(s); recovery pending: {checkedPublication.RecoveryPending}");
        foreach (var verdict in checkedPublication.Receipt.Changes.Where(_ => _.Kind != "unchanged"))
        {
            AnsiConsole.WriteLine($"{verdict.Kind}: {verdict.Path ?? "(destination)"}{(verdict.Reason is null ? string.Empty : $" — {verdict.Reason}")}{Details(verbose, verdict.BeforeSha256, verdict.AfterSha256, verdict.Sources)}");
        }

        WriteManifest(checkedPublication.Receipt.Manifest, "pending");
        WriteGuidance(checkedPublication);
    }

    /// <summary>
    /// Writes the guidance for a refused edited scaffold file, when there is any.
    /// </summary>
    /// <param name="checkedPublication">The check outcome.</param>
    public static void WriteGuidance(ArtifactPublicationCheckResult checkedPublication)
    {
        if (checkedPublication.Guidance is { } guidance)
        {
            AnsiConsole.WriteLine($"hint: {guidance}");
        }
    }

    /// <summary>
    /// Writes one line per kept scaffold file and per untouched customization location.
    /// </summary>
    /// <param name="published">The publication outcome.</param>
    public static void WriteNotes(ArtifactPublicationResult published)
    {
        foreach (var kept in published.Receipt.Kept ?? [])
        {
            AnsiConsole.WriteLine($"kept: {kept.Path} — {kept.Reason}");
        }

        foreach (var untouched in published.Receipt.Untouched ?? [])
        {
            AnsiConsole.WriteLine($"untouched: {untouched}");
        }
    }

    /// <summary>
    /// Writes the concise result of a publication: counts, then every write and deletion in receipt order.
    /// </summary>
    /// <param name="destination">The destination directory.</param>
    /// <param name="published">The publication outcome.</param>
    /// <param name="recovered">Whether an interrupted publication was recovered first.</param>
    public static void WritePublished(string destination, ArtifactPublicationResult published, bool recovered)
    {
        AnsiConsole.WriteLine(destination);
        AnsiConsole.WriteLine($"Rendered: {published.Written} written, {published.Removed} removed, {published.Unchanged} unchanged; recovered: {recovered}");
    }

    /// <summary>
    /// Writes the receipt rows of a publication.
    /// </summary>
    /// <param name="published">The publication outcome.</param>
    /// <param name="verbose">Whether to add before/after hashes and semantic sources to each row.</param>
    public static void WriteChanges(ArtifactPublicationResult published, bool verbose)
    {
        foreach (var change in published.Receipt.Changes)
        {
            AnsiConsole.WriteLine($"{change.Kind}: {change.Path}{Details(verbose, change.BeforeSha256, change.AfterSha256, change.Sources)}");
        }

        WriteManifest(published.Receipt.Manifest, "updated");
        WriteNotes(published);
    }

    static void WriteManifest(ArtifactPublicationManifestReceipt? manifest, string state)
    {
        if (manifest is not null && !string.Equals(manifest.BaseSha256, manifest.Sha256, StringComparison.Ordinal))
        {
            AnsiConsole.WriteLine($"manifest: {manifest.Path} {state}");
        }
    }

    static string Details(bool verbose, string? before, string? after, IReadOnlyList<ArtifactSource> sources)
    {
        if (!verbose)
        {
            return string.Empty;
        }

        var details = $" [{Short(before)} -> {Short(after)}]";
        return sources.Count == 0 ? details : $"{details} sources: {string.Join(", ", sources.Select(_ => _.Address ?? _.Id))}";
    }

    static string Short(string? hash) => hash is null ? "-" : hash[..Math.Min(HashLength, hash.Length)];
}
