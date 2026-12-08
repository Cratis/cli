// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// Writes the verification report in the requested format.
/// </summary>
internal static class RunVerificationOutput
{
    /// <summary>
    /// Writes the report as exactly one document or one block of lines.
    /// </summary>
    /// <param name="format">The output format.</param>
    /// <param name="report">The report.</param>
    internal static void Write(string format, RunVerificationReport report)
    {
        switch (format)
        {
            case OutputFormats.Plain:
                foreach (var step in report.Steps)
                {
                    Console.WriteLine($"{step.Name}\t{step.Status}\t{step.DurationMs}\t{Detail(step)}");
                }
                break;
            case OutputFormats.Table:
                WriteTable(report);
                break;
            default:
                OutputFormatter.WriteObject(format, report);
                break;
        }
    }

    static void WriteTable(RunVerificationReport report)
    {
        foreach (var step in report.Steps)
        {
            var (mark, color) = step.Status switch
            {
                VerifyStep.Passed => ("✓", OutputFormatter.Success),
                VerifyStep.Failed => ("✗", OutputFormatter.Danger),
                _ => ("-", OutputFormatter.Muted)
            };
            var detail = Detail(step);
            var suffix = detail.Length == 0 ? string.Empty : $" {detail.EscapeMarkup()}";
            AnsiConsole.MarkupLine($"  [{color.ToMarkup()}]{mark}[/] {step.Name} [{OutputFormatter.Muted.ToMarkup()}]{step.DurationMs}ms[/]{suffix}");
        }

        AnsiConsole.MarkupLine(report.Ok ? $"  [{OutputFormatter.Success.ToMarkup()}]Verified[/]" : $"  [{OutputFormatter.Danger.ToMarkup()}]Failed at {report.FailedStep}[/]");
    }

    static string Detail(VerifyStep step)
    {
        var error = Flatten(step.Error?.Message);
        if (step.Name != "stop" || step.Diagnostics is not { } cleanup) return error;
        var notes = cleanup.Items.Select(note => Flatten(note.Message));
        return string.Join("; ", error.Length == 0 ? notes : notes.Prepend(error));
    }

    static string Flatten(string? text) => text is null ? string.Empty : text.ReplaceLineEndings(" ").Replace('\t', ' ');
}
