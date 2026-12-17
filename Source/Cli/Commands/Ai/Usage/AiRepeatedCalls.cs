// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai.Usage;

internal static class AiRepeatedCalls
{
    internal static IReadOnlyList<AiRepeatedCall> Find(IEnumerable<(string Tool, string ArgumentsHash)> calls, int threshold)
    {
        var counts = new Dictionary<(string Tool, string ArgumentsHash), (int Count, int LongestRun)>();
        (string Tool, string ArgumentsHash)? previous = null;
        var run = 0;
        foreach (var call in calls)
        {
            run = previous == call ? run + 1 : 1;
            previous = call;
            var (count, longestRun) = counts.GetValueOrDefault(call);
            counts[call] = (count + 1, Math.Max(longestRun, run));
        }

        return [.. counts.Where(item => item.Value.Count >= threshold)
            .OrderByDescending(item => item.Value.Count)
            .ThenBy(item => item.Key.Tool, StringComparer.Ordinal)
            .Select(item => new AiRepeatedCall(item.Key.Tool, item.Key.ArgumentsHash, item.Value.Count, item.Value.LongestRun))];
    }
}
