// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Spectre.Console;

namespace Cratis.Cli.for_CliApp;

[Collection(CliSpecsCollection.Name)]
public class when_running_with_an_unknown_option : Specification
{
    [Theory]
    [InlineData("--nonsense", "--nonsense")]
    [InlineData("--dry-run", "--dry-run")]
    [InlineData("-- --nonsense", "--nonsense")]
    public async Task should_reject_before_showing_version_information(string arguments, string option)
    {
        string[] args = ["version", "--output", "json", .. arguments.Split(' ')];
        var result = await Run(args);

        result.ExitCode.ShouldEqual(ExitCodes.ValidationError);
        result.Output.ShouldBeEmpty();
        var error = JsonElement.Parse(result.Error);
        error.GetProperty("error").GetString().ShouldEqual(ExitCodes.ValidationErrorCode);
        error.GetProperty("message").GetString().ShouldEqual($"Unknown option '{option}'.");
        error.GetProperty("suggestion").GetString().ShouldContain("cratis version --help");
    }

    [Fact]
    public async Task should_refuse_a_misspelled_generate_option()
    {
        var result = await Run(["screenplay", "generate", "--output", "plain", "--reprot"]);

        result.ExitCode.ShouldEqual(ExitCodes.ValidationError);
        result.Output.ShouldContain("Unknown option '--reprot'.");
        result.Output.ShouldContain("cratis screenplay generate --help");
    }

    [Fact]
    public async Task should_keep_the_specs_usage_exit_code()
    {
        var result = await Run(["specs", "--nonsense"]);

        result.ExitCode.ShouldEqual(2);
    }

    static async Task<(int ExitCode, string Output, string Error)> Run(string[] args)
    {
        await using var output = new StringWriter();
        await using var error = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(output), Ansi = AnsiSupport.No });
        console.Profile.Width = 300;
        var previousConsole = AnsiConsole.Console;
        var previousOutput = Console.Out;
        var previousError = Console.Error;
        try
        {
            AnsiConsole.Console = console;
            Console.SetOut(output);
            Console.SetError(error);
            var exitCode = await CliApp.Create(console, args).RunAsync(args, TestContext.Current.CancellationToken);
            return (exitCode, output.ToString(), error.ToString());
        }
        finally
        {
            AnsiConsole.Console = previousConsole;
            Console.SetOut(previousOutput);
            Console.SetError(previousError);
        }
    }
}
