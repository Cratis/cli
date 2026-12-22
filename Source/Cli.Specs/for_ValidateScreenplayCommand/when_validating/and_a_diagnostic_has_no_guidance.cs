// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Diagnostics;

namespace Cratis.Cli.for_ValidateScreenplayCommand.when_validating;

[Collection(CliSpecsCollection.Name)]
public class and_a_diagnostic_has_no_guidance : given.a_reporting_validate_screenplay_command
{
    // A code the compiler does not know never gains guidance, unlike a real one.
    static readonly Diagnostic _compilerDiagnostic = Diagnostic.Error("TEST0001", "an error", new SourceLocation(3, 5));

    void Establish() =>
        _validation.Validate(Arg.Any<string>()).Returns(new ValidatedScreenplay(
            1,
            [
                new ScreenplayDiagnostic(ScreenplayDiagnosticSeverity.Error, _compilerDiagnostic.Code, _compilerDiagnostic.Message, "MyApp.play(3,5)")
                {
                    Guidance = ScreenplayDiagnosticGuidance.Of(_compilerDiagnostic)
                }
            ]));

    [Fact]
    async Task should_leave_the_json_diagnostic_without_a_guidance_field()
    {
        await Execute();

        var diagnostics = JsonSerializer.Deserialize<JsonElement>(FirstLine(_error.ToString())).GetProperty("diagnostics");
        diagnostics.GetArrayLength().ShouldEqual(1);
        diagnostics[0].TryGetProperty("guidance", out _).ShouldBeFalse();
    }

    [Fact]
    async Task should_print_only_the_message_line_in_text()
    {
        _settings.Output = OutputFormats.Plain;
        await Execute();

        _error.ToString().ShouldContain("error TEST0001");
        _error.ToString().ShouldNotContain("hint:");
        _error.ToString().ShouldNotContain("example:");
    }

    static string FirstLine(string text) => text.ReplaceLineEndings("\n").Split('\n')[0];
}
