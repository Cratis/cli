// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Cli.Commands.Ai.Testing;

namespace Cratis.Cli.Commands.Ai.Usage;

/// <summary>
/// Joins local agent usage with GitHub pull requests and CI.
/// </summary>
[CommandEffect(CommandEffect.ReadOnly)]
[CliCommand("join", "Join local agent sessions to issues, pull requests, CI on the head SHA and cost. Reads GitHub through gh unless --offline.", Branch = typeof(AiBranch.Usage))]
[LlmDescription("Joins structured local session attribution to pull requests and CI using GET requests through the user's gh login. Use --offline for a local-only join. Writes CSV only when --csv is specified; never prints prompt or tool text.")]
[CliExample("ai", "usage", "join", "--since", "2026-10-19", "--csv", "join.csv")]
public sealed class AiUsageJoinCommand : AsyncCommand<AiUsageJoinSettings>
{
    /// <inheritdoc/>
    public override async Task<int> ExecuteAsync(CommandContext context, AiUsageJoinSettings settings, CancellationToken cancellationToken)
    {
        var format = settings.ResolveOutputFormat();
        if (settings.Csv is { } destination && !HasCsvDirectory(destination))
        {
            OutputFormatter.WriteError(format, "--csv must name a file in an existing directory.", errorCode: ExitCodes.ValidationErrorCode);
            return ExitCodes.ValidationError;
        }

        var root = settings.Path ?? Environment.GetEnvironmentVariable("PI_CODING_AGENT_SESSION_DIR")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".pi", "agent", "sessions");
        if (!Directory.Exists(root))
        {
            OutputFormatter.WriteError(format, "Session log directory not found.", errorCode: ExitCodes.NotFoundCode);
            return ExitCodes.NotFound;
        }

        var scan = AiSessionLogs.Scan(root, settings.SinceUtc, [new PiSessionLogReader()], AiUsageRedaction.FromEnvironment(), settings.RepeatThreshold);
        var gitHub = settings.Offline ? null : new GhUsageGitHub(new AiTestProcess(), TimeSpan.FromSeconds(settings.Timeout));
        var result = await AiUsageJoin.Join(scan, gitHub, cancellationToken);
        if (settings.Csv is { } csv && !TryWriteCsv(csv, result.Rows))
        {
            OutputFormatter.WriteError(format, "Could not write the requested CSV file.", errorCode: ExitCodes.ValidationErrorCode);
            return ExitCodes.ValidationError;
        }

        Write(format, result, settings.Sessions);
        return result.Summary.RowsNotJoined.ContainsKey(AiUsageJoinStatus.GitHubUnavailable) ? ExitCodes.Inconclusive : ExitCodes.Success;
    }

    static bool HasCsvDirectory(string path)
    {
        try
        {
            return !string.IsNullOrEmpty(Path.GetFileName(path)) && Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(path)));
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    static bool TryWriteCsv(string path, AiUsageJoinRow[] rows)
    {
        try
        {
            using var writer = File.CreateText(path);
            AiUsageJoinCsv.Write(writer, rows);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    static void Write(string format, AiUsageJoinResult result, bool sessions)
    {
        var summary = result.Summary;
        var output = new
        {
            summary.TotalCost,
            summary.AttributedCost,
            summary.UnattributedCost,
            summary.UnattributedSessions,
            summary.MergedPullRequests,
            summary.CostPerMergedPullRequest,
            summary.PullRequestsWithoutCi,
            summary.RowsNotJoined,
            result.Diagnostics,
            UnattributedSessionIndex = sessions ? summary.UnattributedSessionIndex : null,
            result.Rows
        };
        OutputFormatter.WriteObject(format, output, _ => Render(format, result, sessions));
    }

    static void Render(string format, AiUsageJoinResult result, bool sessions)
    {
        var summary = result.Summary;
        var values = new List<string[]>
        {
            new[] { "Total cost (USD)", Number(summary.TotalCost) },
            new[] { "Attributed cost (USD)", Number(summary.AttributedCost) },
            new[] { "Unattributed cost (USD)", Number(summary.UnattributedCost) },
            new[] { "Unattributed sessions", Number(summary.UnattributedSessions) },
            new[] { "Merged pull requests", Number(summary.MergedPullRequests) },
            new[] { "Mean cost per merged pull request (USD)", Money(summary.CostPerMergedPullRequest.Mean) },
            new[] { "Median cost per merged pull request (USD)", Money(summary.CostPerMergedPullRequest.Median) },
            new[] { "Pull requests without CI", Number(summary.PullRequestsWithoutCi) }
        };
        values.AddRange(summary.RowsNotJoined.OrderBy(item => item.Key, StringComparer.Ordinal)
            .Select(item => new[] { $"Rows not joined: {item.Key}", Number(item.Value) }));
        OutputFormatter.Write(format, values, ["Measure", "Value"], row => row);
        if (result.Diagnostics.Count > 0) OutputFormatter.Write(format, result.Diagnostics, ["Diagnostics"], diagnostic => [diagnostic]);
        if (sessions) OutputFormatter.Write(format, summary.UnattributedSessionIndex, ["Unattributed session", "Lane"], session => [session.Id, session.Lane]);
    }

    static string Number(IFormattable value) => value.ToString(null, CultureInfo.InvariantCulture);

    static string Money(decimal? value) => value is { } amount ? Number(amount) : "-";
}
