// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_ScreenplayGuideCommand;

public class when_printing_the_guide : for_CliApp.given.a_cli_process
{
    const int HardCap = 5500;

    string _guide;
    string _text;
    int _textExitCode;
    JsonElement _json;

    async Task Because()
    {
        _guide = ScreenplayGuide.Read();
        await Run("screenplay", "guide", "-o", "plain");
        _text = _output;
        _textExitCode = _exitCode;
        await Run("screenplay", "guide", "-o", "json");
        _json = JsonElement.Parse(_output);
    }

    [Fact] void should_exit_successfully() => _textExitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_name_the_bundled_screenplay_version_first() => _text.Split('\n')[0].ShouldEqual($"Screenplay {ScreenplayGuide.ScreenplayVersion}");
    [Fact] void should_print_the_card_verbatim() => _text.ShouldContain(_guide);
    [Fact] void should_report_the_screenplay_version_as_json() => _json.GetProperty("screenplayVersion").GetString().ShouldEqual(ScreenplayGuide.ScreenplayVersion);
    [Fact] void should_report_the_card_and_its_size_as_json() => (_json.GetProperty("guide").GetString(), _json.GetProperty("characters").GetInt32()).ShouldEqual((_guide, _guide.Length));
    [Fact] void should_fit_the_size_budget() => _guide.Length.ShouldBeLessThanOrEqual(HardCap);
}
