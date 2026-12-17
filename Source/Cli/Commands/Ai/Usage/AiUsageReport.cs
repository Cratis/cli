// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai.Usage;

internal sealed record AiUsageTotals(int Sessions, int RootSessions, int ChildSessions, decimal OwnCost, decimal NestedToolCost);

internal sealed record AiUsageFiles(int Read, int Unrecognized, int Unreadable, int Duplicates, int MalformedLines);

internal sealed record AiUsageLane(string Lane, int Sessions, decimal Cost);

internal sealed record AiUsageModel(string Model, decimal Cost);

internal sealed record AiUsageHandoffs(int Calls, int Compactions, decimal? CallsPerCompaction);

internal sealed record AiUsageLoop(string SessionId, string Lane, string Tool, string ArgumentsHash, int Count, int LongestRun);

internal sealed record AiUsageToolError(string Tool, int Calls, int Errors, decimal Rate);

internal sealed record AiUsageInterventions(int Messages, int Sessions);

internal sealed record AiUsageReport(
    AiUsageTotals Totals,
    AiUsageFiles Files,
    IReadOnlyList<AiUsageLane> ByLane,
    IReadOnlyList<AiUsageModel> ByModel,
    AiUsageHandoffs Handoffs,
    IReadOnlyList<AiUsageLoop> Loops,
    IReadOnlyList<AiUsageToolError> ToolErrors,
    AiUsageInterventions HumanInterventions,
    IReadOnlyList<AiSessionRecord>? Sessions)
{
    internal static AiUsageReport From(AiSessionScan scan, bool includeSessions)
    {
        var sessions = scan.Sessions;
        var roots = sessions.Where(record => record.ParentId is null).ToArray();
        var handoffCalls = sessions.Sum(record => record.HandoffCalls);
        var compactions = sessions.Sum(record => record.Compactions);
        var interventions = roots.Where(record => record.UserMessages > 1).ToArray();
        return new(
            new(
                sessions.Count,
                roots.Length,
                sessions.Count - roots.Length,
                AiUsageCost.Sum(sessions.Select(record => record.OwnCost)),
                AiUsageCost.Sum(sessions.Select(record => record.NestedToolCost))),
            new(scan.FilesRead, scan.UnrecognizedFiles, scan.UnreadableFiles, scan.DuplicateFiles, scan.MalformedLines),
            [.. sessions.GroupBy(record => record.Lane, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new AiUsageLane(group.Key, group.Count(), AiUsageCost.Sum(group.Select(record => record.OwnCost))))],
            [.. sessions.SelectMany(record => record.CostByModel).GroupBy(cost => cost.Key, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new AiUsageModel(group.Key, AiUsageCost.Sum(group.Select(cost => cost.Value))))],
            new(handoffCalls, compactions, compactions == 0 ? null : (decimal)handoffCalls / compactions),
            [.. sessions.SelectMany(session => session.RepeatedCalls.Select(call => new AiUsageLoop(session.Id, session.Lane, call.Tool, call.ArgumentsHash, call.Count, call.LongestRun)))
                .OrderByDescending(loop => loop.Count).Take(20)],
            FindToolErrors(sessions),
            new(interventions.Sum(record => record.UserMessages - 1), interventions.Length),
            includeSessions ? sessions : null);
    }

    static IReadOnlyList<AiUsageToolError> FindToolErrors(IReadOnlyList<AiSessionRecord> sessions) =>
        [.. sessions.SelectMany(record => record.Tools).GroupBy(tool => tool.Tool, StringComparer.Ordinal)
            .Select(group => (Tool: group.Key, Calls: group.Sum(tool => tool.Calls), Errors: group.Sum(tool => tool.Errors)))
            .Where(tool => tool.Errors > 0)
            .Select(tool => new AiUsageToolError(tool.Tool, tool.Calls, tool.Errors, tool.Calls > 0 ? (decimal)tool.Errors / tool.Calls : 0m))
            .OrderByDescending(tool => tool.Rate).ThenBy(tool => tool.Tool, StringComparer.Ordinal)];
}
