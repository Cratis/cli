// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai.Usage;

internal static class AiUsageJoinStatus
{
    internal const string Joined = "joined";
    internal const string NoPullRequest = "no-pull-request";
    internal const string PullRequestNotFound = "pull-request-not-found";
    internal const string GitHubUnavailable = "github-unavailable";
    internal const string Offline = "offline";
}

internal sealed record AiUsageJoinRow(
    string? Issue,
    string? PullRequest,
    string JoinStatus,
    int Sessions,
    IReadOnlyList<string> SessionIds,
    IReadOnlyList<string> Lanes,
    decimal Cost,
    decimal CostShare,
    string? HeadSha = null,
    string? State = null,
    bool? Merged = null,
    DateTimeOffset? CreatedAt = null,
    DateTimeOffset? MergedAt = null,
    int? CiRuns = null,
    string? CiConclusion = null,
    double? CiQueueSeconds = null,
    double? CiRunSeconds = null);

internal sealed record AiUsageJoinSession(string Id, string Lane);

internal sealed record AiUsageJoinCostPerPullRequest(decimal? Mean, decimal? Median);

internal sealed record AiUsageJoinSummary(
    decimal TotalCost,
    decimal AttributedCost,
    decimal UnattributedCost,
    int UnattributedSessions,
    int MergedPullRequests,
    AiUsageJoinCostPerPullRequest CostPerMergedPullRequest,
    int PullRequestsWithoutCi,
    IReadOnlyDictionary<string, int> RowsNotJoined,
    IReadOnlyList<AiUsageJoinSession> UnattributedSessionIndex);

internal sealed record AiUsageJoinResult(AiUsageJoinRow[] Rows, AiUsageJoinSummary Summary, IReadOnlyList<string> Diagnostics);
