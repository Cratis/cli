// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Diagnostics;

namespace Cratis.Cli.for_ValidateScreenplayCommand.when_validating;

[Collection(CliSpecsCollection.Name)]
public class and_a_diagnostic_has_no_guidance : given.a_reporting_validate_screenplay_command
{
    /// <summary>
    /// A code the compiler does not know never gains guidance, unlike a real one.
    /// </summary>
    static readonly Diagnostic _compilerDiagnostic = Diagnostic.Error("TEST0001", "an error", new SourceLocation(3, 5));

    JsonElement _diagnostics;
    string _text;

    void Establish() =>
        _validation.Validate(Arg.Any<string>()).Returns(new ValidatedScreenplay(
            1,
            [
                new ScreenplayDiagnostic(ScreenplayDiagnosticSeverity.Error, _compilerDiagnostic.Code, _compilerDiagnostic.Message, "MyApp.play(3,5)")
                {
                    Guidance = ScreenplayDiagnosticGuidance.Of(_compilerDiagnostic)
                }
            ]));

    async Task Because()
    {
        await Execute();
        _diagnostics = JsonSerializer.Deserialize<JsonElement>(FirstLine(_error.ToString())).GetProperty("diagnostics");

        _error.GetStringBuilder().Clear();
        _settings.Output = OutputFormats.Plain;
        await Execute();
        _text = _error.ToString();
    }

    [Fact] void should_report_the_diagnostic_in_json() => _diagnostics.GetArrayLength().ShouldEqual(1);
    [Fact] void should_leave_the_json_diagnostic_without_a_guidance_field() => _diagnostics[0].TryGetProperty("guidance", out _).ShouldBeFalse();
    [Fact] void should_print_the_message_in_text() => _text.ShouldContain("error TEST0001");
    [Fact] void should_print_no_hint_in_text() => _text.ShouldNotContain("hint:");
    [Fact] void should_print_no_example_in_text() => _text.ShouldNotContain("example:");

    static string FirstLine(string text) => text.ReplaceLineEndings("\n").Split('\n')[0];
}
