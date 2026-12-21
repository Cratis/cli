// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Cratis.Cli.Commands.Ai.Usage;

internal interface IAiUsageGitHub
{
    Task<AiGitHubPullRequest?> PullRequest(AiPullRequestReference pullRequest, CancellationToken ct);

    Task<IReadOnlyList<AiGitHubWorkflowRun>> WorkflowRuns(string repository, string headSha, CancellationToken ct);
}

internal sealed partial record AiPullRequestReference(string Repository, int Number)
{
    [GeneratedRegex(@"\A(?!\.{1,2}/)[A-Za-z0-9_.-]+/(?!\.{1,2}\z)[A-Za-z0-9_.-]+\z", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex RepositoryName { get; }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Repository}#{Number}");

    internal static AiPullRequestReference? Parse(string value)
    {
        var separator = value.IndexOf('#', StringComparison.Ordinal);
        if (separator < 0 || !IsRepository(value[..separator]) ||
            !int.TryParse(value.AsSpan(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number <= 0)
        {
            return null;
        }

        return new(value[..separator], number);
    }

    internal static bool IsRepository(string value) => RepositoryName.IsMatch(value);
}

internal sealed record AiGitHubPullRequest(
    AiPullRequestReference Reference,
    string HeadSha,
    string? MergeCommitSha,
    string State,
    DateTimeOffset CreatedAt,
    DateTimeOffset? MergedAt);

internal sealed record AiGitHubWorkflowRun(long Id, string Name, string? Conclusion, IReadOnlyList<AiGitHubJob> Jobs);

internal sealed record AiGitHubJob(
    string Name,
    string? Conclusion,
    [property: JsonPropertyName("created_at")] DateTimeOffset? CreatedAt,
    [property: JsonPropertyName("started_at")] DateTimeOffset? StartedAt,
    [property: JsonPropertyName("completed_at")] DateTimeOffset? CompletedAt);

/// <summary>
/// The exception that is thrown when GitHub enrichment cannot continue.
/// </summary>
/// <param name="message">The safe diagnostic for the unavailable enrichment.</param>
internal sealed class AiGitHubUnavailable(string message) : Exception(message);
