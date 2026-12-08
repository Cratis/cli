// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Cli.Commands.Specs;

/// <summary>
/// The human form of the specification report: the model's diagnostics, compact or detailed results, and the counts.
/// </summary>
internal static class SpecificationReportText
{
    internal static void Write(SpecificationReport report, TextWriter output, bool compact)
    {
        foreach (var diagnostic in report.Diagnostics)
        {
            output.WriteLine($"{Located(diagnostic.Location)}: {diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}");
        }

        foreach (var result in report.Results)
        {
            if (compact) output.WriteLine(CompactResult(result));
            else WriteDetail(result, output);
        }

        output.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "{0}: {1} discovered, {2} selected, {3} executed; {4} passed, {5} failed, {6} unsupported",
            report.Outcome,
            report.Discovered,
            report.Selected,
            report.Executed,
            report.Passed,
            report.Failed,
            report.Unsupported));
    }

    static string CompactResult(SpecificationResult result) => result.Outcome switch
    {
        SpecificationOutcome.Passed => $"PASS {result.Address}",
        SpecificationOutcome.Failed => $"FAIL {result.Address}{FirstLineSuffix(result.Failures.FirstOrDefault())}",
        _ => $"UNSUPPORTED {result.Address}{FirstLineSuffix(UnsupportedDetail(result))}"
    };

    static string? UnsupportedDetail(SpecificationResult result) => result.Capability is null || result.Reason is null
        ? result.Reason ?? result.Capability
        : $"{result.Capability}: {result.Reason}";

    static string FirstLineSuffix(string? detail)
    {
        using var lines = new StringReader(detail ?? string.Empty);
        var first = lines.ReadLine();
        return string.IsNullOrWhiteSpace(first) ? string.Empty : $": {first}";
    }

    static void WriteDetail(SpecificationResult result, TextWriter output)
    {
        output.WriteLine($"{result.Outcome}: {result.Address}");
        foreach (var failure in result.Failures) output.WriteLine($"  {failure}");
        if (result.Capability is not null) output.WriteLine($"  {result.Capability}: {result.Reason}");
    }

    static string Located(SpecificationLocation? location) => location is null
        ? "(0,0)"
        : string.Format(CultureInfo.InvariantCulture, "{0}({1},{2})", location.Path, location.Line, location.Column);
}
