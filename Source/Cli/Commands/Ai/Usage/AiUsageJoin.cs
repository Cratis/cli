// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai.Usage;

internal static class AiUsageJoin
{
    internal static async Task<AiUsageJoinResult> Join(AiSessionScan scan, IAiUsageGitHub? gitHub, CancellationToken ct)
    {
        var sessions = scan.Sessions.DistinctBy(session => session.Id, StringComparer.Ordinal)
            .ToDictionary(session => session.Id, StringComparer.Ordinal);
        var attributions = sessions.Values.Select(Attribution.For).ToDictionary(item => item.Id, item => item.Keys, StringComparer.Ordinal);
        var resolved = new Dictionary<string, AttributionKey[]>(StringComparer.Ordinal);
        var contributions = new List<Contribution>();
        var attributed = new List<AiSessionRecord>();
        var unattributed = new List<AiSessionRecord>();
        foreach (var session in sessions.Values)
        {
            ct.ThrowIfCancellationRequested();
            var keys = Resolve(session.Id, sessions, attributions, resolved);
            (keys.Length == 0 ? unattributed : attributed).Add(session);
            AddShares(contributions, session, keys);
        }

        var rows = contributions.GroupBy(item => (item.Key.Issue?.ToUpperInvariant(), item.Key.PullRequest?.ToUpperInvariant()))
            .Select(group => CreateRow(group.First().Key, group))
            .OrderBy(row => row.Issue, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.PullRequest, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var diagnostics = await Enrich(rows, gitHub, ct);
        return new(rows, Summarize(rows, sessions.Values, attributed, unattributed), diagnostics);
    }

    static AttributionKey[] Resolve(
        string id,
        Dictionary<string, AiSessionRecord> sessions,
        IReadOnlyDictionary<string, AttributionKey[]> attributions,
        Dictionary<string, AttributionKey[]> resolved)
    {
        var current = id;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        AttributionKey[] keys = [];
        while (current is not null && sessions.TryGetValue(current, out var session) && visited.Add(current))
        {
            if (resolved.TryGetValue(current, out var inherited))
            {
                keys = inherited;
                break;
            }
            if (attributions[current] is { Length: > 0 } own)
            {
                keys = own;
                break;
            }
            current = session.ParentId;
        }
        foreach (var ancestor in visited) resolved[ancestor] = keys;
        return keys;
    }

    static void AddShares(List<Contribution> contributions, AiSessionRecord session, AttributionKey[] keys)
    {
        if (keys.Length == 0) return;

        var remaining = session.OwnCost;
        for (var index = 0; index < keys.Length; index++)
        {
            // Divide the remainder so fractional decimal rounding does not leave cost unallocated.
            var share = remaining / (keys.Length - index);
            contributions.Add(new(keys[index], session, share));
            remaining -= share;
        }
    }

    static AiUsageJoinRow CreateRow(AttributionKey key, IEnumerable<Contribution> group)
    {
        var items = group.ToArray();
        return new(
            key.Issue,
            key.PullRequest,
            key.PullRequest is null ? AiUsageJoinStatus.NoPullRequest : AiUsageJoinStatus.Offline,
            items.Length,
            [.. items.Select(item => item.Session.Id).Order(StringComparer.Ordinal)],
            [.. items.Select(item => item.Session.Lane).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)],
            AiUsageCost.Sum(items.Select(item => item.Session.OwnCost)),
            AiUsageCost.Sum(items.Select(item => item.Share)));
    }

    static async Task<IReadOnlyList<string>> Enrich(AiUsageJoinRow[] rows, IAiUsageGitHub? gitHub, CancellationToken ct)
    {
        if (gitHub is null)
        {
            return rows.Any(row => row.PullRequest is not null) ? ["Offline: pull request and CI details were not queried."] : [];
        }

        var detailsByPullRequest = new Dictionary<string, (AiGitHubPullRequest? PullRequest, IReadOnlyList<AiGitHubWorkflowRun> Runs)>(StringComparer.OrdinalIgnoreCase);
        string? diagnostic = null;
        for (var index = 0; index < rows.Length; index++)
        {
            ct.ThrowIfCancellationRequested();
            var row = rows[index];
            if (row.PullRequest is not { } reference) continue;

            try
            {
                if (!detailsByPullRequest.TryGetValue(reference, out var details))
                {
                    if (diagnostic is not null)
                    {
                        rows[index] = row with { JoinStatus = AiUsageJoinStatus.GitHubUnavailable };
                        continue;
                    }
                    var key = AiPullRequestReference.Parse(reference)!;
                    var pullRequest = await gitHub.PullRequest(key, ct);
                    var runs = pullRequest is null ? [] : await gitHub.WorkflowRuns(key.Repository, pullRequest.HeadSha, ct);
                    details = (pullRequest, runs);
                    detailsByPullRequest.Add(reference, details);
                }
                rows[index] = WithDetails(row, details.PullRequest, details.Runs);
            }
            catch (AiGitHubUnavailable exception)
            {
                diagnostic = exception.Message;
                rows[index] = row with { JoinStatus = AiUsageJoinStatus.GitHubUnavailable };
            }
        }
        return diagnostic is null ? [] : [diagnostic];
    }

    static AiUsageJoinRow WithDetails(AiUsageJoinRow row, AiGitHubPullRequest? pullRequest, IReadOnlyList<AiGitHubWorkflowRun> runs)
    {
        if (pullRequest is null) return row with { JoinStatus = AiUsageJoinStatus.PullRequestNotFound };

        var jobs = runs.SelectMany(run => run.Jobs).ToArray();
        return row with
        {
            JoinStatus = AiUsageJoinStatus.Joined,
            HeadSha = pullRequest.HeadSha,
            State = pullRequest.State,
            Merged = pullRequest.MergedAt.HasValue,
            CreatedAt = pullRequest.CreatedAt.ToUniversalTime(),
            MergedAt = pullRequest.MergedAt?.ToUniversalTime(),
            CiRuns = runs.Count,
            CiConclusion = Conclusion(runs),
            CiQueueSeconds = Seconds(jobs, job => job.StartedAt - job.CreatedAt),
            CiRunSeconds = Seconds(jobs, job => job.CompletedAt - job.StartedAt)
        };
    }

    static string? Conclusion(IReadOnlyList<AiGitHubWorkflowRun> runs)
    {
        if (runs.Count == 0) return null;
        if (runs.Any(run => run.Conclusion == "failure")) return "failure";
        if (runs.All(run => run.Conclusion == "success")) return "success";
        return runs.Any(run => string.IsNullOrEmpty(run.Conclusion)) ? "pending" : "mixed";
    }

    static double? Seconds(AiGitHubJob[] jobs, Func<AiGitHubJob, TimeSpan?> elapsed)
    {
        if (jobs.Length == 0) return null;

        var seconds = 0d;
        foreach (var job in jobs)
        {
            if (elapsed(job) is not { } duration) return null;
            seconds += duration.TotalSeconds;
        }
        return seconds;
    }

    static AiUsageJoinSummary Summarize(
        AiUsageJoinRow[] rows,
        IEnumerable<AiSessionRecord> sessions,
        IReadOnlyList<AiSessionRecord> attributed,
        List<AiSessionRecord> unattributed)
    {
        var mergedCosts = rows.Where(row => row.Merged is true)
            .GroupBy(row => row.PullRequest, StringComparer.OrdinalIgnoreCase)
            .Select(group => AiUsageCost.Sum(group.Select(row => row.CostShare)))
            .Order()
            .ToArray();
        return new(
            AiUsageCost.Sum(sessions.Select(session => session.OwnCost)),
            AiUsageCost.Sum(attributed.Select(session => session.OwnCost)),
            AiUsageCost.Sum(unattributed.Select(session => session.OwnCost)),
            unattributed.Count,
            mergedCosts.Length,
            CostsPerPullRequest(mergedCosts),
            rows.Where(row => row.CiRuns is 0).Select(row => row.PullRequest).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            rows.Where(row => row.JoinStatus != AiUsageJoinStatus.Joined)
                .GroupBy(row => row.JoinStatus, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal),
            [.. unattributed.OrderBy(session => session.Id, StringComparer.Ordinal).Select(session => new AiUsageJoinSession(session.Id, session.Lane))]);
    }

    static AiUsageJoinCostPerPullRequest CostsPerPullRequest(decimal[] costs)
    {
        if (costs.Length == 0) return new(null, null);

        var middle = costs.Length / 2;
        var median = costs.Length % 2 == 1 ? costs[middle] : (costs[middle - 1] / 2) + (costs[middle] / 2);
        return new(AiUsageCost.Sum(costs.Select(cost => cost / costs.Length)), median);
    }

    sealed record AttributionKey(string? Issue, string? PullRequest);

    sealed record Attribution(string Id, AttributionKey[] Keys)
    {
        internal static Attribution For(AiSessionRecord session)
        {
            var issues = session.Issues.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();
            var pullRequests = session.PullRequests.Select(AiPullRequestReference.Parse).OfType<AiPullRequestReference>()
                .Select(reference => reference.ToString()).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();
            if (issues.Length == 0) return new(session.Id, [.. pullRequests.Select(pr => new AttributionKey(null, pr))]);
            if (pullRequests.Length == 0) return new(session.Id, [.. issues.Select(issue => new AttributionKey(issue, null))]);
            return new(session.Id, [.. issues.SelectMany(issue => pullRequests.Select(pr => new AttributionKey(issue, pr)))]);
        }
    }

    sealed record Contribution(AttributionKey Key, AiSessionRecord Session, decimal Share);
}
