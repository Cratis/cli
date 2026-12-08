// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_ValidateScreenplayCommand.when_validating;

public class and_diagnostics_are_filtered : given.a_completeness_cli_process
{
    const string InformationalDiagnostic = "PLAY0469";
    const string CompletenessWarning = "PLAY0536";

    [Theory]
    [InlineData("table")]
    [InlineData("plain")]
    public async Task should_hide_information_behind_one_summary_line(string format)
    {
        WriteInformationalModel();
        _format = format;

        await Run("--executable", "--min-severity", "warning");

        _exitCode.ShouldEqual(ExitCodes.Success);
        using var error = new StringReader(_error);
        var lines = _error.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        lines.Length.ShouldEqual(1);
        lines[0].StartsWith("2 information diagnostics hidden", StringComparison.Ordinal).ShouldBeTrue();
    }

    [Theory]
    [InlineData("plain")]
    public async Task should_write_the_plain_summary_on_one_line(string format)
    {
        WriteInformationalModel();
        _format = format;

        await Run("--executable", "--min-severity", "warning");

        var lines = _output.ReplaceLineEndings("\n").Trim('\n').Split('\n');
        lines.Length.ShouldEqual(1);
        lines[0].ShouldContain("valid and executable ");
        lines[0].ShouldContain(": 1 file(s), 0 error(s), 0 warning(s), 2 information; source and executable binding");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_keep_the_json_fields_and_count_only_hidden_diagnostics(bool hideInformation)
    {
        WriteInformationalModel();
        await Run("--executable", "--min-severity", hideInformation ? "warning" : "information");

        _exitCode.ShouldEqual(ExitCodes.Success);
        using var payload = JsonDocument.Parse(_error);
        var diagnostics = payload.RootElement.GetProperty("diagnostics");
        if (hideInformation)
        {
            diagnostics.GetArrayLength().ShouldEqual(0);
            payload.RootElement.GetProperty("suppressed").GetInt32().ShouldEqual(2);
        }
        else
        {
            diagnostics.EnumerateArray().Select(diagnostic => diagnostic.GetProperty("code").GetString()).ShouldContain(InformationalDiagnostic);
            payload.RootElement.TryGetProperty("suppressed", out _).ShouldBeFalse();
        }
    }

    [Theory]
    [InlineData("json")]
    [InlineData("json-compact")]
    public async Task should_name_the_full_count_on_stdout_while_stderr_respects_the_severity(string format)
    {
        WriteInformationalModel();
        _format = format;

        await Run("--executable", "--min-severity", "warning");

        _exitCode.ShouldEqual(ExitCodes.Success);
        using var summary = JsonDocument.Parse(_output);
        summary.RootElement.GetProperty("diagnosticCount").GetInt32().ShouldEqual(2);
        summary.RootElement.GetProperty("diagnostics").GetInt32().ShouldEqual(2);
        using var diagnostics = JsonDocument.Parse(_error);
        diagnostics.RootElement.GetProperty("diagnostics").GetArrayLength().ShouldEqual(0);
        diagnostics.RootElement.GetProperty("suppressed").GetInt32().ShouldEqual(2);
    }

    [Theory]
    [InlineData(false, ExitCodes.Success)]
    [InlineData(true, ExitCodes.ValidationError)]
    public async Task should_evaluate_warnings_as_errors_even_when_warnings_are_hidden(bool warningsAsErrors, int exitCode)
    {
        _format = "plain";
        string[] gate = warningsAsErrors ? ["--warnings-as-errors"] : [];
        await Run(["--check", "event-consumers", "--min-severity", "error", .. gate]);

        _exitCode.ShouldEqual(exitCode);
        _error.ShouldNotContain(CompletenessWarning);
        _error.ShouldContain("1 warning diagnostics hidden");
    }

    void WriteInformationalModel() => File.WriteAllText(_document, string.Join('\n',
        "module Projects",
        "  feature Registration",
        "    slice StateChange Register",
        "      command RegisterProject",
        "        code String identifier",
        "        produces ProjectRegistered",
        "          for code",
        "          code = code",
        "      event ProjectRegistered",
        "        code String",
        "      screen Register",
        "        action RegisterProject for screen"));
}
