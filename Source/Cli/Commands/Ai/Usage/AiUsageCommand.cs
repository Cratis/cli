// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Cli.Commands.Ai.Usage;

/// <summary>Reports usage from local agent session logs.</summary>
[CommandEffect(CommandEffect.ReadOnly)]
[CliCommand("usage", "Analyze local agent session logs: cost, loops, handoffs and human interventions. Local only.", Branch = typeof(AiBranch.Usage), IsBranchDefault = true)]
[LlmDescription("Read-only and local: reads session logs, makes no network calls, writes nothing. Aggregate by default; --sessions adds a per-session index without prompt or tool text.")]
[CliExample("ai", "usage", "--since", "2026-10-01", "--output", "json")]
public sealed class AiUsageCommand : AsyncCommand<AiUsageSettings>
{
    /// <inheritdoc/>
    public override async Task<int> ExecuteAsync(CommandContext context, AiUsageSettings settings, CancellationToken cancellationToken)
    {
        var root = settings.Path ?? Environment.GetEnvironmentVariable("PI_CODING_AGENT_SESSION_DIR")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".pi", "agent", "sessions");
        var redaction = AiUsageRedaction.FromEnvironment();
        if (!Directory.Exists(root))
        {
            await Console.Error.WriteLineAsync($"Session log directory not found: {redaction.Path(root)}");
            return ExitCodes.NotFound;
        }

        var scan = AiSessionLogs.Scan(root, settings.SinceUtc, [new PiSessionLogReader()], redaction, settings.RepeatThreshold);
        return Write(settings.ResolveOutputFormat(), AiUsageReport.From(scan, settings.Sessions));
    }

    internal static int Write(string format, AiUsageReport report)
    {
        if (string.Equals(format, OutputFormats.Json, StringComparison.Ordinal) ||
            string.Equals(format, OutputFormats.JsonCompact, StringComparison.Ordinal) ||
            string.Equals(format, OutputFormats.JsonQuiet, StringComparison.Ordinal) ||
            string.Equals(format, OutputFormats.Quiet, StringComparison.Ordinal))
        {
            OutputFormatter.WriteObject(format, ForOutput(report));
        }
        else
        {
            Render(format, report);
        }

        return ExitCodes.Success;
    }

    static object ForOutput(AiUsageReport report) => new
    {
        Totals = report.Totals with { OwnCost = RoundMoney(report.Totals.OwnCost), NestedToolCost = RoundMoney(report.Totals.NestedToolCost) },
        report.Files,
        ByLane = report.ByLane.Select(lane => lane with { Cost = RoundMoney(lane.Cost) }),
        ByModel = report.ByModel.Select(model => model with { Cost = RoundMoney(model.Cost) }),
        report.Handoffs,
        report.Loops,
        report.ToolErrors,
        report.HumanInterventions,
        Sessions = report.Sessions?.Select(session => new
        {
            session.Id,
            session.ParentId,
            session.Harness,
            session.Lane,
            session.Cwd,
            session.Started,
            session.Ended,
            CostByModel = session.CostByModel.ToDictionary(cost => cost.Key, cost => RoundMoney(cost.Value), StringComparer.Ordinal),
            OwnCost = RoundMoney(session.OwnCost),
            NestedToolCost = RoundMoney(session.NestedToolCost),
            session.Tools,
            session.RepeatedCalls,
            session.UserMessages,
            session.Compactions,
            session.HandoffCalls,
            session.Issues,
            session.PullRequests,
            session.MalformedLines
        })
    };

    static void Render(string format, AiUsageReport report)
    {
        var totals = report.Totals;
        var files = report.Files;
        var handoffs = report.Handoffs;
        var interventions = report.HumanInterventions;
        WriteSection<string[]>(
            format,
            "Totals",
            ["Measure", "Value"],
            [
                ["Sessions", Count(totals.Sessions)],
                ["Root sessions", Count(totals.RootSessions)],
                ["Child sessions", Count(totals.ChildSessions)],
                ["Own cost (USD)", Money(totals.OwnCost)],
                ["Nested tool cost (USD)", Money(totals.NestedToolCost)],
                ["Files read", Count(files.Read)],
                ["Unrecognized files", Count(files.Unrecognized)],
                ["Unreadable files", Count(files.Unreadable)],
                ["Duplicate files", Count(files.Duplicates)],
                ["Malformed lines", Count(files.MalformedLines)],
                ["Handoff calls", Count(handoffs.Calls)],
                ["Compactions", Count(handoffs.Compactions)],
                ["Handoffs per compaction", handoffs.CallsPerCompaction?.ToString("0.##", CultureInfo.InvariantCulture) ?? "-"],
                ["Human interventions", Count(interventions.Messages)],
                ["Sessions with interventions", Count(interventions.Sessions)]
            ],
            row => row);
        WriteSection(
            format,
            "By lane",
            ["Lane", "Sessions", "Cost (USD)"],
            report.ByLane,
            lane => [lane.Lane, Count(lane.Sessions), Money(lane.Cost)]);
        WriteSection(
            format,
            "By model",
            ["Model", "Cost (USD)"],
            report.ByModel,
            model => [model.Model, Money(model.Cost)]);
        WriteSection(
            format,
            "Repeated calls",
            ["Lane", "Session", "Tool", "Argument hash", "Count", "Longest run"],
            report.Loops,
            loop => [loop.Lane, loop.SessionId, loop.Tool, loop.ArgumentsHash, Count(loop.Count), Count(loop.LongestRun)]);
        WriteSection(
            format,
            "Tool errors",
            ["Tool", "Calls", "Errors", "Rate"],
            report.ToolErrors,
            tool => [tool.Tool, Count(tool.Calls), Count(tool.Errors), tool.Rate.ToString("0.##%", CultureInfo.InvariantCulture)]);
        if (report.Sessions is { } sessions)
        {
            WriteSection(
                format,
                "Sessions",
                ["Session", "Parent", "Lane", "Working directory", "Own cost (USD)", "Nested tool cost (USD)"],
                sessions,
                session => [session.Id, session.ParentId ?? "-", session.Lane, session.Cwd, Money(session.OwnCost), Money(session.NestedToolCost)]);
        }
    }

    static void WriteSection<T>(string format, string title, string[] columns, IEnumerable<T> items, Func<T, string[]> row)
    {
        if (format != OutputFormats.Plain) OutputFormatter.WriteSection(title);
        OutputFormatter.Write(format, items, columns, row);
    }

    static decimal RoundMoney(decimal value) => Math.Round(value, 4, MidpointRounding.ToEven);

    static string Money(decimal value) => RoundMoney(value).ToString("0.0000", CultureInfo.InvariantCulture);

    static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);
}
