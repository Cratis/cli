// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Spectre.Console;

namespace Cratis.Cli.for_AuthStatusCommand.when_reporting_status;

[Collection(CliSpecsCollection.Name)]
public class with_an_unused_login_in_table_output : given.an_auth_status
{
    readonly StringWriter _consoleOutput = new();
    IAnsiConsole _previousConsole = null!;

    void Establish()
    {
        _settings.Output = OutputFormats.Table;
        _previousConsole = AnsiConsole.Console;
        AnsiConsole.Console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(_consoleOutput), Ansi = AnsiSupport.No });
        AnsiConsole.Console.Profile.Width = 1000;
    }

    [Theory]
    [InlineData("chronicle://other:35000", "cratis chronicle login <USERNAME>")]
    [InlineData("chronicle://production:35000/?auth=none", "authentication explicitly")]
    [InlineData("chronicle://production:35000/?apiKey=fixture", "authentication explicitly")]
    async Task should_show_the_hint_for_the_selected_connection(string server, string hint)
    {
        _settings.Server = server;
        await ExecuteStatus();

        _consoleOutput.ToString().ShouldContain(hint);
    }

    protected override void CleanUp()
    {
        AnsiConsole.Console = _previousConsole;
        _consoleOutput.Dispose();
        base.CleanUp();
    }
}
