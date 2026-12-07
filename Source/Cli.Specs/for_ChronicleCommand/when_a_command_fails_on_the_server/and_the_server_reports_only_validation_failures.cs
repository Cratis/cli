// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Commands;

namespace Cratis.Cli.for_ChronicleCommand.when_a_command_fails_on_the_server;

public class and_the_server_reports_only_validation_failures : when_administrator_is_required.given.an_administrative_command_context
{
    const string ValidationMessage = "Username must not be empty";
    int _result;

    void Establish() => AddUserAnswers(new CommandResult
    {
        IsAuthorized = true,
        ValidationResults = [new() { Message = ValidationMessage }]
    });

    async Task Because() => _result = await AddUser();

    [Fact] void should_exit_with_a_server_error() => _result.ShouldEqual(ExitCodes.ServerError);
    [Fact] void should_show_the_validation_message() => _error.ToString().ShouldContain(ValidationMessage);
}
