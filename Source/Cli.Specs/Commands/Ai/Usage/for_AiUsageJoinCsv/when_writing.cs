// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoinCsv;

public class when_writing : Specification
{
    string _csv;

    void Because()
    {
        using var writer = new StringWriter(CultureInfo.GetCultureInfo("de-DE"));
        AiUsageJoinCsv.Write(writer,
        [
            new("Example/Widgets#1", "Example/Widgets#10", "joined", 2, ["one", "two"], ["l235", "lane,\"next\"\r\nline"], 1.5m, 0.75m, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "closed", true, new DateTimeOffset(2026, 10, 19, 10, 0, 0, TimeSpan.FromHours(1)), CiRuns: 1, CiConclusion: "success", CiRunSeconds: 30.25),
            new("=formula", "+plus", "offline", 1, ["-minus"], ["@at"], 0m, 0m)
        ]);
        _csv = writer.ToString();
    }

    [Fact] void should_write_the_documented_columns_in_order() => _csv[.._csv.IndexOf("\r\n", StringComparison.Ordinal)].ShouldEqual(
        "issue,pullRequest,joinStatus,sessions,sessionIds,lanes,cost,costShare,headSha,state,merged,createdAt,mergedAt,ciRuns,ciConclusion,ciQueueSeconds,ciRunSeconds");
    [Fact] void should_quote_separators() => _csv.Contains(",one;two,\"l235;lane,\"\"next\"\"\r\nline\",1.5,0.75,", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_neutralize_formula_prefixes() => _csv.Contains("\r\n'=formula,'+plus,offline,1,'-minus,'@at,", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_write_times_in_utc_and_leave_unavailable_durations_empty() => _csv.Contains(",2026-10-19T09:00:00.0000000Z,,1,success,,30.25\r\n", StringComparison.Ordinal).ShouldBeTrue();
}
