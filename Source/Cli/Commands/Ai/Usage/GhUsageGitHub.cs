// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Cli.Commands.Ai.Testing;

namespace Cratis.Cli.Commands.Ai.Usage;

internal sealed class GhUsageGitHub(IAiTestProcess process, TimeSpan timeout) : IAiUsageGitHub
{
    const string PullRequestFields = "{head: .head.sha, merge: .merge_commit_sha, state, created: .created_at, merged: .merged_at}";
    const string WorkflowFields = ".workflow_runs[] | {id, name, conclusion}";
    const string JobFields = ".jobs[] | {name, conclusion, created_at, started_at, completed_at}";
    const string InvalidResponse = "GitHub returned an unexpected response; enrichment stopped.";

    public async Task<AiGitHubPullRequest?> PullRequest(AiPullRequestReference pullRequest, CancellationToken ct)
    {
        if (!AiPullRequestReference.IsRepository(pullRequest.Repository) || pullRequest.Number <= 0)
        {
            throw Unavailable("Invalid pull request reference; GitHub enrichment stopped.");
        }

        var endpoint = string.Create(CultureInfo.InvariantCulture, $"repos/{pullRequest.Repository}/pulls/{pullRequest.Number}");
        var output = await Get(endpoint, PullRequestFields, paginate: false, ct);
        if (output is null) return null;

        var data = Read<PullRequestData>(output);
        if (!IsSha(data.Head) || data.Created is null || data.State is not ("open" or "closed"))
        {
            throw Unavailable(InvalidResponse);
        }

        return new(pullRequest, data.Head!, IsSha(data.Merge) ? data.Merge : null, data.State, data.Created.Value, data.Merged);
    }

    public async Task<IReadOnlyList<AiGitHubWorkflowRun>> WorkflowRuns(string repository, string headSha, CancellationToken ct)
    {
        if (!AiPullRequestReference.IsRepository(repository) || !IsSha(headSha))
        {
            throw Unavailable("Invalid workflow lookup identifiers; GitHub enrichment stopped.");
        }

        var output = await Get($"repos/{repository}/actions/runs?head_sha={headSha}&per_page=100", WorkflowFields, paginate: true, ct);
        var runs = new List<AiGitHubWorkflowRun>();
        foreach (var run in ReadLines<WorkflowData>(output!))
        {
            if (run.Id <= 0) throw Unavailable(InvalidResponse);

            var endpoint = string.Create(CultureInfo.InvariantCulture, $"repos/{repository}/actions/runs/{run.Id}/jobs?per_page=100");
            var jobs = await Get(endpoint, JobFields, paginate: true, ct);
            runs.Add(new(run.Id, run.Name ?? string.Empty, run.Conclusion, [.. ReadLines<AiGitHubJob>(jobs!)]));
        }

        return runs;
    }

    static bool IsSha(string? value) => value is { Length: 40 } && value.All(char.IsAsciiHexDigit);

    static AiGitHubUnavailable Unavailable(string message) => new(AiUsageRedaction.FromEnvironment().Text(message));

    static T Read<T>(string output)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(output, OutputFormatter.JsonSerializerOptions) ?? throw Unavailable(InvalidResponse);
        }
        catch (JsonException)
        {
            throw Unavailable(InvalidResponse);
        }
    }

    static IEnumerable<T> ReadLines<T>(string output)
    {
        using var reader = new StringReader(output);
        while (reader.ReadLine() is { } line)
        {
            if (!string.IsNullOrWhiteSpace(line)) yield return Read<T>(line);
        }
    }

    async Task<string?> Get(string endpoint, string projection, bool paginate, CancellationToken ct)
    {
        IReadOnlyList<string> arguments = paginate ? ["api", "--paginate", endpoint, "--jq", projection] : ["api", endpoint, "--jq", projection];
        var result = await process.Run(new("gh", arguments, Path.GetTempPath()), timeout, ct);
        ct.ThrowIfCancellationRequested();
        if (result.Status == "skipped") throw Unavailable("The gh executable is unavailable; GitHub enrichment stopped.");
        if (result.Output.Length >= AiTestStreamCapture.Limit) throw Unavailable("GitHub response exceeded the gh output limit; enrichment stopped.");
        if (result.ExitCode != 0)
        {
            if (!paginate && result.ExitCode is not null && result.StandardError.Contains("Not Found", StringComparison.OrdinalIgnoreCase)) return null;
            throw Unavailable("The gh request failed; check gh authentication or retry with --offline.");
        }

        // AiTestProcess appends stderr to stdout; never pass warnings to the JSON reader.
        return result.Output.EndsWith(result.StandardError, StringComparison.Ordinal)
            ? result.Output[..(result.Output.Length - result.StandardError.Length)]
            : result.Output;
    }

    sealed record PullRequestData(string? Head, string? Merge, string? State, DateTimeOffset? Created, DateTimeOffset? Merged);

    sealed record WorkflowData(long Id, string? Name, string? Conclusion);
}
