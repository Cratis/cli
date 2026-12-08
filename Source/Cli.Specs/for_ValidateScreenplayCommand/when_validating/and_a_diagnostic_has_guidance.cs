// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_ValidateScreenplayCommand.when_validating;

public class and_a_diagnostic_has_guidance : given.a_completeness_cli_process
{
    void Establish() => File.WriteAllText(_document, "module M\n  feature F\n    slice StateView View\n      readmodel Summary\n        returned Boolean\n");

    [Theory]
    [InlineData("plain")]
    public async Task should_show_the_valid_form_beneath_the_message_in_text(string format)
    {
        _format = format;
        await Run("--executable");

        var lines = _error.ReplaceLineEndings("\n").Split('\n');
        var message = Array.FindIndex(lines, line => line.StartsWith("error PLAY0273", StringComparison.Ordinal));
        (message >= 0).ShouldBeTrue();
        lines[message + 1].ShouldContain("hint: Primitive types are");
        lines[message + 3].Trim().ShouldEqual("returned Bool");
    }

    [Fact]
    async Task should_report_the_guidance_on_the_diagnostic_in_json()
    {
        await Run("--executable");

        var guidance = JsonSerializer.Deserialize<JsonElement>(FirstLine(_error)).GetProperty("diagnostics")[0].GetProperty("guidance");
        guidance.GetProperty("example").GetString().ShouldEqual("returned Bool");
        guidance.GetProperty("hint").GetString().ShouldContain("Bool");
        _exitCode.ShouldEqual(ExitCodes.ValidationError);
    }

    static string FirstLine(string text) => text.ReplaceLineEndings("\n").Split('\n')[0];
}
