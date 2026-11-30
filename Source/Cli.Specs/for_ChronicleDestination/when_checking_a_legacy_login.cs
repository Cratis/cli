// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.for_AuthStatusCommand.given;
using Spectre.Console;

namespace Cratis.Cli.for_ChronicleDestination;

[Collection(CliSpecsCollection.Name)]
public class when_checking_a_legacy_login : an_auth_status
{
    readonly StringWriter _consoleOutput = new();
    IAnsiConsole _previousConsole = null!;

    void Establish()
    {
        _configuration.GetCurrentContext().TokenBindingVersion = null;
        _settings.Output = OutputFormats.Table;
        _previousConsole = AnsiConsole.Console;
        AnsiConsole.Console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(_consoleOutput), Ansi = AnsiSupport.No });
        AnsiConsole.Console.Profile.Width = 1000;
    }

    async Task Because() => await ExecuteStatus();

    [Fact] void should_tell_the_user_how_to_sign_in_again() => _consoleOutput.ToString().ShouldContain("cratis chronicle login");

    protected override void CleanUp()
    {
        AnsiConsole.Console = _previousConsole;
        _consoleOutput.Dispose();
        base.CleanUp();
    }
}
