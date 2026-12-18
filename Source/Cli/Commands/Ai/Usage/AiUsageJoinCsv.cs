// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Cli.Commands.Ai.Usage;

internal static class AiUsageJoinCsv
{
    const string Header = "issue,pullRequest,joinStatus,sessions,sessionIds,lanes,cost,costShare,headSha,state,merged,createdAt,mergedAt,ciRuns,ciConclusion,ciQueueSeconds,ciRunSeconds";

    internal static void Write(TextWriter writer, IEnumerable<AiUsageJoinRow> rows)
    {
        writer.Write(Header);
        writer.Write("\r\n");
        foreach (var row in rows)
        {
            string?[] cells =
            [
                row.Issue, row.PullRequest, row.JoinStatus, Number<int>(row.Sessions),
                string.Join(';', row.SessionIds), string.Join(';', row.Lanes), Number<decimal>(row.Cost), Number<decimal>(row.CostShare),
                row.HeadSha, row.State, row.Merged switch { true => "true", false => "false", null => null },
                Timestamp(row.CreatedAt), Timestamp(row.MergedAt), Number(row.CiRuns), row.CiConclusion,
                Number(row.CiQueueSeconds), Number(row.CiRunSeconds)
            ];
            writer.Write(string.Join(',', cells.Select(Escape)));
            writer.Write("\r\n");
        }
    }

    static string? Number<T>(T? value)
        where T : struct, IFormattable => value?.ToString(null, CultureInfo.InvariantCulture);

    static string? Timestamp(DateTimeOffset? value) => value?.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);

    static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        var cell = value[0] is '=' or '+' or '-' or '@' ? $"'{value}" : value;
        return cell.AsSpan().ContainsAny(",\"\r\n") ? $"\"{cell.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : cell;
    }
}
