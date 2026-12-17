// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Cratis.Cli.Commands.Ai.Usage;

internal sealed partial class PiSessionLogReader : IAiSessionLogReader
{
    const string HandoffTool = "context_handoff";
    const string OtherTool = "(other)";
    const string SummaryModel = "(summary)";

    public string Harness => "pi";

    [GeneratedRegex(@"<!--\s*agent-trace:v1\b(?<fields>[^>]*)-->", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex TraceMarker { get; }

    [GeneratedRegex(@"issue=(?<reference>[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+#\d+)", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex IssueReference { get; }

    [GeneratedRegex(@"https://github\.com/(?<owner>[A-Za-z0-9_.-]+)/(?<repo>[A-Za-z0-9_.-]+)/pull/(?<number>\d+)", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PullRequestUrl { get; }

    [GeneratedRegex(@"\A[A-Za-z0-9_.:-]{1,64}\z", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex ToolName { get; }

    public bool Recognizes(string firstLine)
    {
        try
        {
            using var document = JsonDocument.Parse(firstLine);
            var header = document.RootElement;
            return Text(header, "type") == "session" && Text(header, "id") is not null;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or OverflowException)
        {
            return false;
        }
    }

    public AiSessionRecord Read(string fileName, string firstLine, IEnumerable<string> remainingLines, AiUsageRedaction redaction, int repeatThreshold)
    {
        using var document = JsonDocument.Parse(firstLine);
        var header = document.RootElement;
        var id = SessionId(Text(header, "id") ?? string.Empty);
        var parent = ParentId(Text(header, "parentSession"));
        var cwd = redaction.Path(Text(header, "cwd") ?? string.Empty);
        var started = Timestamp(header);
        var session = new Session(redaction, started);
        foreach (var line in remainingLines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            try
            {
                using var entry = JsonDocument.Parse(line);
                session.Observe(entry.RootElement);
            }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException or OverflowException)
            {
                session.MalformedLines++;
            }
        }
        return session.ToRecord(id, parent, Harness, cwd, started, repeatThreshold);
    }

    static string SessionId(string id)
    {
        if (Guid.TryParseExact(id, "D", out var uuid)) return uuid.ToString("D");

        // Recognize future headers with string IDs, but never put an arbitrary identifier in the report.
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(id));
        return new Guid(hash.AsSpan(0, 16)).ToString("D");
    }

    static string? ParentId(string? path)
    {
        if (path is null) return null;

        var name = Path.GetFileName(path.Replace('\\', '/'));
        if (name.EndsWith(".gz", StringComparison.Ordinal)) name = name[..^3];
        if (name.EndsWith(".jsonl", StringComparison.Ordinal)) name = name[..^6];
        var id = name[(name.LastIndexOf('_') + 1)..];
        return Guid.TryParseExact(id, "D", out var uuid) ? uuid.ToString("D") : null;
    }

    static JsonElement Property(JsonElement value, string name) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) ? property : default;

    static string? Text(JsonElement value, string name)
    {
        var property = Property(value, name);
        return property.ValueKind == JsonValueKind.String ? property.GetString() : null;
    }

    static DateTimeOffset? Timestamp(JsonElement value)
    {
        var timestamp = Property(value, "timestamp");
        return timestamp.ValueKind == JsonValueKind.String && timestamp.TryGetDateTimeOffset(out var result) ? result : null;
    }

    static decimal? Cost(JsonElement value)
    {
        var total = Property(Property(Property(value, "usage"), "cost"), "total");
        return total.ValueKind == JsonValueKind.Number && total.TryGetDecimal(out var amount) ? amount : null;
    }

    static IEnumerable<string> StringValues(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => [value.GetString()!],
        JsonValueKind.Array => value.EnumerateArray().SelectMany(StringValues),
        JsonValueKind.Object => value.EnumerateObject().SelectMany(property => StringValues(property.Value)),
        _ => []
    };

    static IEnumerable<string> FindIssues(JsonElement arguments) =>
        StringValues(arguments).SelectMany(text => TraceMarker.Matches(text))
            .SelectMany(marker => IssueReference.Matches(marker.Groups["fields"].Value))
            .Select(issue => issue.Groups["reference"].Value);

    static IEnumerable<string> FindPullRequests(JsonElement content)
    {
        if (content.ValueKind != JsonValueKind.Array) return [];

        return content.EnumerateArray()
            .Where(block => Text(block, "type") == "text")
            .Select(block => Text(block, "text")).OfType<string>()
            .SelectMany(text => PullRequestUrl.Matches(text))
            .Select(url => $"{url.Groups["owner"].Value}/{url.Groups["repo"].Value}#{url.Groups["number"].Value}");
    }

    static bool CreatesPullRequest(string? rawName, JsonElement arguments) =>
        rawName == "bash" && Text(arguments, "command")?.Contains("gh pr create", StringComparison.Ordinal) == true;

    sealed class Session(AiUsageRedaction redaction, DateTimeOffset? started)
    {
        readonly Dictionary<string, decimal> _costs = [];
        readonly Dictionary<string, AiToolUse> _tools = [];
        readonly List<(string Tool, string ArgumentsHash)> _calls = [];
        readonly HashSet<string> _prCalls = [];
        readonly HashSet<string> _issues = [];
        readonly HashSet<string> _pullRequests = [];
        DateTimeOffset? _ended = started;
        decimal _nestedToolCost;
        int _userMessages;
        int _compactions;
        int _handoffCalls;

        internal int MalformedLines { get; set; }

        internal void Observe(JsonElement entry)
        {
            if (Timestamp(entry) is { } timestamp && (_ended is null || timestamp > _ended)) _ended = timestamp;

            switch (Text(entry, "type"))
            {
                case "message":
                    ObserveMessage(Property(entry, "message"));
                    break;
                case "compaction":
                    _compactions++;
                    ObserveSummary(entry);
                    break;
                case "branch_summary":
                    ObserveSummary(entry);
                    break;
            }
        }

        internal AiSessionRecord ToRecord(string id, string? parent, string harness, string cwd, DateTimeOffset? start, int repeatThreshold) =>
            new(
                id,
                parent,
                harness,
                AiUsageLanes.For(cwd),
                cwd,
                start,
                _ended,
                _costs,
                _nestedToolCost,
                [.. _tools.Values.OrderBy(tool => tool.Tool, StringComparer.Ordinal)],
                AiRepeatedCalls.Find(_calls, repeatThreshold),
                _userMessages,
                _compactions,
                _handoffCalls,
                [.. _issues.Order(StringComparer.Ordinal)],
                [.. _pullRequests.Order(StringComparer.Ordinal)],
                MalformedLines);

        void ObserveMessage(JsonElement message)
        {
            switch (Text(message, "role"))
            {
                case "assistant":
                    ObserveAssistant(message);
                    break;
                case "toolResult":
                    ObserveToolResult(message);
                    break;
                case "user":
                    _userMessages++;
                    break;
            }
        }

        void ObserveAssistant(JsonElement message)
        {
            var model = redaction.Text(Text(message, "model") ?? "unknown");
            _costs[model] = AiUsageCost.Add(_costs.GetValueOrDefault(model), Cost(message) ?? 0m);
            var content = Property(message, "content");
            if (content.ValueKind != JsonValueKind.Array) return;

            foreach (var block in content.EnumerateArray())
            {
                if (Text(block, "type") == "toolCall") ObserveCall(block);
            }
        }

        void ObserveCall(JsonElement block)
        {
            var rawName = Text(block, "name");
            var tool = GetTool(rawName);
            var arguments = Property(block, "arguments");
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(arguments.ValueKind == JsonValueKind.Undefined ? string.Empty : arguments.GetRawText()));
            _calls.Add((tool.Tool, Convert.ToHexStringLower(hash.AsSpan(0, 6))));
            _tools[tool.Tool] = tool with { Calls = tool.Calls + 1 };
            if (rawName == HandoffTool) _handoffCalls++;
            if (CreatesPullRequest(rawName, arguments) && Text(block, "id") is { } id) _prCalls.Add(id);
            foreach (var issue in FindIssues(arguments)) AddReference(_issues, issue);
        }

        void ObserveToolResult(JsonElement message)
        {
            _nestedToolCost = AiUsageCost.Add(_nestedToolCost, Cost(message) ?? 0m);
            if (Property(message, "isError").ValueKind == JsonValueKind.True)
            {
                var tool = GetTool(Text(message, "toolName"));
                _tools[tool.Tool] = tool with { Errors = tool.Errors + 1 };
            }
            if (Text(message, "toolCallId") is not { } id || !_prCalls.Contains(id)) return;

            foreach (var pullRequest in FindPullRequests(Property(message, "content"))) AddReference(_pullRequests, pullRequest);
        }

        void ObserveSummary(JsonElement entry)
        {
            if (Cost(entry) is { } cost) _costs[SummaryModel] = AiUsageCost.Add(_costs.GetValueOrDefault(SummaryModel), cost);
        }

        AiToolUse GetTool(string? rawName)
        {
            var redacted = rawName is not null && ToolName.IsMatch(rawName) ? redaction.Text(rawName) : OtherTool;
            var name = ToolName.IsMatch(redacted) ? redacted : OtherTool;
            return _tools.GetValueOrDefault(name) ?? new(name, 0, 0);
        }

        void AddReference(HashSet<string> references, string reference)
        {
            // Keep the shape constraint even when a reference happens to contain a known secret.
            if (redaction.Text(reference) == reference) references.Add(reference);
        }
    }
}
