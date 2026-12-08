// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_ValidateScreenplayCommand.when_validating;

public class and_a_diagnostic_has_no_guidance : given.a_completeness_cli_process
{
    void Establish() => File.WriteAllText(_document, "module M\n  feature F\n    slice Invalid\n");

    [Fact]
    async Task should_leave_the_json_diagnostic_without_a_guidance_field()
    {
        await Run();

        JsonSerializer.Deserialize<JsonElement>(FirstLine(_error)).GetProperty("diagnostics").EnumerateArray()
            .Any(diagnostic => diagnostic.TryGetProperty("guidance", out _)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("plain")]
    public async Task should_print_only_the_message_line_in_text(string format)
    {
        _format = format;
        await Run();

        _error.ShouldNotContain("hint:");
        _error.ShouldNotContain("example:");
    }

    static string FirstLine(string text) => text.ReplaceLineEndings("\n").Split('\n')[0];
}
