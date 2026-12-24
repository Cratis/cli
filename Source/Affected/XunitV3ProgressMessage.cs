// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Cratis.Affected;

internal sealed partial class XunitV3ProgressMessage
{
    [JsonPropertyName("$type")]
    public string? Type { get; init; }
    public string? TestClassUniqueID { get; init; }
    public string? TestClassName { get; init; }
    public string? TestUniqueID { get; init; }
    public string? TestDisplayName { get; init; }
    public int TestsTotal { get; init; }
    public int TestsFailed { get; init; }
    public int TestsSkipped { get; init; }
    public int TestsNotRun { get; init; }
    public decimal ExecutionTime { get; init; }
    public string? Output { get; init; }
    public string? Message { get; init; }
    public string? Reason { get; init; }
    public string[]? ExceptionTypes { get; init; }
    public string[]? Messages { get; init; }
    public string[]? StackTraces { get; init; }
    public string[]? Warnings { get; init; }

    [GeneratedRegex(@"(?:\x1B\[[0-9;]*m)+\z", RegexOptions.NonBacktracking)]
    private static partial Regex ColorSuffix { get; }

    internal static XunitV3ProgressMessage? Parse(string line, out int jsonStart)
    {
        jsonStart = line.IndexOf("{\"$type\":\"", StringComparison.Ordinal);
        if (jsonStart < 0)
        {
            return null;
        }

        try
        {
            var json = WithoutTrailingColor(line[jsonStart..].TrimEnd());
            return JsonSerializer.Deserialize(json, ReporterJson.Default.XunitV3ProgressMessage);
        }
        catch (JsonException)
        {
            // Test code can write arbitrary text to the same stream as the reporter.
            return null;
        }
    }

    internal static string WithoutTrailingColor(string text) => ColorSuffix.Replace(text, string.Empty);

    [JsonSerializable(typeof(XunitV3ProgressMessage))]
    internal sealed partial class ReporterJson : JsonSerializerContext;
}
