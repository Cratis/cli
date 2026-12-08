// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ScreenplayDiagnosticsWriter.when_formatting_a_line;

public class and_the_diagnostic_has_a_code : Specification
{
    const string Hash = "0000000000000000000000000000000000000000000000000000000000000000";

    [Theory]
    [InlineData(ScreenplayDiagnosticSeverity.Error, "MyApp.play(3,1)", "SP0200", "error SP0200 MyApp.play(3,1): ")]
    [InlineData(ScreenplayDiagnosticSeverity.Warning, "MyApp.play(0,0)", "SP0200", "warning SP0200 MyApp.play: ")]
    [InlineData(ScreenplayDiagnosticSeverity.Information, "MyApp.play", "", "info MyApp.play: ")]
    [InlineData(ScreenplayDiagnosticSeverity.Error, null, "SP0200", "error SP0200: ")]
    [InlineData(ScreenplayDiagnosticSeverity.Error, "file-" + Hash + "(3,1)", "SP0200", "error SP0200: ")]
    public void should_write_one_unescaped_line(ScreenplayDiagnosticSeverity severity, string? location, string code, string prefix)
    {
        var diagnostic = new ScreenplayDiagnostic(severity, code, $"Unknown \"café\".\r\nSee sem1:{Hash}.", location);

        var line = ScreenplayDiagnosticsWriter.LineFor(diagnostic);

        line.ShouldEqual(prefix + "Unknown \"café\". See <internal id>.");
    }
}
