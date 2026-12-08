// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Spectre.Console;

namespace Cratis.Cli.for_CliApp;

[Collection(CliSpecsCollection.Name)]
public class when_running_an_unknown_command : Specification
{
    const string LocalDirectory = "unknown-command-hint-dir";

    [Theory]
    [InlineData("validate", "cratis screenplay validate [PATH]")]
    [InlineData("screenplay test", "cratis specs [PATH]")]
    [InlineData("screenplay ./model", "cratis screenplay validate [PATH]")]
    [InlineData("screenplay model.play", "cratis screenplay validate [PATH]")]
    [InlineData("screenplay unknown-command-hint-dir", "cratis screenplay validate [PATH]")]
    [InlineData("validate ./Model", "cratis screenplay validate [PATH]")]
    [InlineData("validate -o json", "cratis screenplay validate [PATH]")]
    [InlineData("validate ./Model -o json", "cratis screenplay validate [PATH]")]
    [InlineData("validate -o=json", "cratis screenplay validate [PATH]")]
    [InlineData("screenplay test ./Model", "cratis specs [PATH]")]
    [InlineData("screenplay -o=json test", "cratis specs [PATH]")]
    [InlineData("screenplay test -o json", "cratis specs [PATH]")]
    [InlineData("screenplay ./model -o json", "cratis screenplay validate [PATH]")]
    [InlineData("screnplay", null)]
    [InlineData("zzzzzzz", null)]
    [InlineData("screenplay zzzzzzz", null)]
    [InlineData("--bogus", null)]
    [InlineData("-- validate", null)]
    public async Task should_hint_only_at_the_mapped_command_and_keep_the_failure(string commandLine, string? hint)
    {
        Directory.CreateDirectory(LocalDirectory);
        try
        {
            var args = commandLine.Split(' ');
            await using var output = new StringWriter();
            var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(output), Ansi = AnsiSupport.No });
            console.Profile.Width = 300;

            var exitCode = await CliApp.Create(console, args).RunAsync(args, TestContext.Current.CancellationToken);

            exitCode.ShouldEqual(-1);
            output.ToString().ShouldContain("Error:");
            output.ToString().Contains("Did you mean: cratis ", StringComparison.Ordinal).ShouldEqual(hint is not null);
            if (hint is not null)
            {
                output.ToString().ShouldContain(hint);
            }
        }
        finally
        {
            Directory.Delete(LocalDirectory);
        }
    }
}
