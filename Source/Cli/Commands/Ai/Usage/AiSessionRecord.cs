// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai.Usage;

internal sealed record AiSessionRecord(
    string Id,
    string? ParentId,
    string Harness,
    string Lane,
    string Cwd,
    DateTimeOffset? Started,
    DateTimeOffset? Ended,
    IReadOnlyDictionary<string, decimal> CostByModel,
    decimal NestedToolCost,
    IReadOnlyList<AiToolUse> Tools,
    IReadOnlyList<AiRepeatedCall> RepeatedCalls,
    int UserMessages,
    int Compactions,
    int HandoffCalls,
    IReadOnlyList<string> Issues,
    IReadOnlyList<string> PullRequests,
    int MalformedLines)
{
    public decimal OwnCost => CostByModel.Values.Sum();
}

internal sealed record AiToolUse(string Tool, int Calls, int Errors);

internal sealed record AiRepeatedCall(string Tool, string ArgumentsHash, int Count, int LongestRun);
