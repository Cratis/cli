// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Cli.Commands.Ai.Usage;

internal static partial class AiUsageLanes
{
    [GeneratedRegex(@"^l[0-9]+(?=[-_]|\z)", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex LaneNumber { get; }

    internal static string For(string redactedCwd)
    {
        var segments = redactedCwd.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0) return "(unknown)";

        var worktrees = Array.IndexOf(segments, ".worktrees");
        if (worktrees < 0 || worktrees == segments.Length - 1) return segments[^1];

        var name = segments[worktrees + 1];
        var prefix = LaneNumber.Match(name);
        return prefix.Success ? prefix.Value : name;
    }
}
