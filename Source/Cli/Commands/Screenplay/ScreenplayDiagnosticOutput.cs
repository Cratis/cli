// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Reports diagnostics for one invocation, counting hidden diagnostics across all of its text output.
/// </summary>
/// <param name="format">The selected output format.</param>
/// <param name="minimum">The lowest visible severity.</param>
internal sealed class ScreenplayDiagnosticOutput(string format, ScreenplayDiagnosticSeverity minimum) : IDisposable
{
    int _hiddenInformation;
    int _hiddenWarnings;

    public void Dispose()
    {
        var count = _hiddenInformation + _hiddenWarnings;
        if (count == 0 || ScreenplayDiagnosticsWriter.IsMachineReadable(format)) return;

        var severity = (_hiddenInformation, _hiddenWarnings) switch
        {
            (0, _) => " warning",
            (_, 0) => " information",
            _ => string.Empty
        };
        var show = _hiddenInformation == 0 ? "warning" : "information";
        Console.Error.WriteLine($"{count}{severity} diagnostics hidden (use --min-severity {show} to show).");
    }

    internal void Write(IEnumerable<ScreenplayDiagnostic> diagnostics, ScreenplayGenerationProvenance? provenance = null)
    {
        var selection = Select(diagnostics);
        _hiddenInformation += selection.HiddenInformation;
        _hiddenWarnings += selection.HiddenWarnings;
        ScreenplayDiagnosticsWriter.Write(format, selection, provenance);
    }

    internal Selection Select(IEnumerable<ScreenplayDiagnostic> diagnostics)
    {
        var visible = new List<ScreenplayDiagnostic>();
        var information = 0;
        var warnings = 0;
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Severity >= minimum) visible.Add(diagnostic);
            else if (diagnostic.Severity == ScreenplayDiagnosticSeverity.Information) information++;
            else warnings++;
        }

        return new(visible, information, warnings);
    }

    internal readonly record struct Selection(IReadOnlyList<ScreenplayDiagnostic> Visible, int HiddenInformation, int HiddenWarnings)
    {
        internal bool IsEmpty => Visible.Count == 0 && Suppressed == 0;

        internal int Suppressed => HiddenInformation + HiddenWarnings;
    }
}
