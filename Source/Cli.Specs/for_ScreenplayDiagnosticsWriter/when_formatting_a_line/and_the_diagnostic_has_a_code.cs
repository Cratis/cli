// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ScreenplayDiagnosticsWriter.when_formatting_a_line;

public class and_the_diagnostic_has_a_code : Specification
{
    const string Hash = "0000000000000000000000000000000000000000000000000000000000000000";

    [Theory]
    [InlineData("MyApp.play(3,1)", "SP0200", "MyApp.play(3,1) SP0200 ")]
    [InlineData("MyApp.play(0,0)", "SP0200", "MyApp.play SP0200 ")]
    [InlineData("MyApp.play", "", "MyApp.play ")]
    [InlineData(null, "SP0200", "SP0200 ")]
    [InlineData("file-" + Hash + "(3,1)", "SP0200", "SP0200 ")]
    public void should_write_one_unescaped_line(string? location, string code, string prefix)
    {
        var diagnostic = new ScreenplayDiagnostic(ScreenplayDiagnosticSeverity.Error, code, $"Unknown \"café\".\r\nSee sem1:{Hash}.", location);

        var line = ScreenplayDiagnosticsWriter.LineFor(diagnostic);

        line.ShouldEqual(prefix + "Unknown \"café\". See <internal id>.");
    }
}
