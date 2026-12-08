// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Spectre.Console;

namespace Cratis.Cli.for_CliApp;

public partial class when_piping_help : given.a_cli_process
{
    [Theory]
    [InlineData("render")]
    [InlineData(null)]
    public async Task should_keep_the_help_content_without_padding(string? command)
    {
        string[] args = command is null ? ["--help"] : [command, "--help"];
        var expanded = await ExpandedHelp(args);
        await Run(args);

        _exitCode.ShouldEqual(ExitCodes.Success);
        _error.ShouldBeEmpty();
        var lines = _output.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        lines.All(line => line == line.TrimEnd()).ShouldBeTrue();
        var options = OptionNames(_output);
        options.ShouldNotBeEmpty();
        options.ShouldEqual(OptionNames(expanded));

        if (command == "render")
        {
            lines.ShouldContain("cratis render ./plays --target cratis --destination ./out --name MyApplication");
            lines.Any(line => line.StartsWith("[PATH]  ", StringComparison.Ordinal)).ShouldBeTrue();
            lines.Any(line => line.StartsWith("-o, --output <FORMAT>  ", StringComparison.Ordinal) && line.EndsWith(" (default: auto)", StringComparison.Ordinal)).ShouldBeTrue();
            (_output.Length * 2 <= expanded.Length).ShouldBeTrue();
        }
        else
        {
            lines.ShouldContain("COMMANDS:");
            lines.Any(line => line.StartsWith("render  ", StringComparison.Ordinal)).ShouldBeTrue();
        }
    }

    static async Task<string> ExpandedHelp(string[] args)
    {
        await using var output = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(output), Ansi = AnsiSupport.No });
        console.Profile.Width = 80;
        var exit = await CliApp.Create(console, args).RunAsync(args, TestContext.Current.CancellationToken);
        exit.ShouldEqual(ExitCodes.Success);
        return output.ToString();
    }

    static string[] OptionNames(string help) => [.. Options.Matches(help).Select(match => match.Groups["option"].Value)];

    // Exclude mentions of flags on continuation lines in the rendered description column.
    [GeneratedRegex(@"^[ \t]{0,8}(?<option>(?:-\w, )?--[a-z][\w-]*)\b", RegexOptions.Multiline | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Options { get; }
}
