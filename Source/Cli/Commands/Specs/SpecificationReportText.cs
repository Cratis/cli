// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Cli.Commands.Specs;

/// <summary>
/// The human form of the specification report: the model's diagnostics, one line per specification with what did not
/// hold beneath it, and the counts.
/// </summary>
internal static class SpecificationReportText
{
    internal static void Write(SpecificationReport report, TextWriter output)
    {
        foreach (var diagnostic in report.Diagnostics)
        {
            output.WriteLine($"{Located(diagnostic.Location)}: {diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}");
        }

        foreach (var result in report.Results)
        {
            output.WriteLine($"{result.Outcome}: {result.Address}");
            foreach (var failure in result.Failures) output.WriteLine($"  {failure}");
            if (result.Capability is not null) output.WriteLine($"  {result.Capability}: {result.Reason}");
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

    static string Located(SpecificationLocation? location) => location is null
        ? "(0,0)"
        : string.Format(CultureInfo.InvariantCulture, "{0}({1},{2})", location.Path, location.Line, location.Column);
}
