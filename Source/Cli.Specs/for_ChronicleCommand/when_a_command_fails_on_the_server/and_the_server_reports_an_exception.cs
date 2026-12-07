// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Commands;

namespace Cratis.Cli.for_ChronicleCommand.when_a_command_fails_on_the_server;

public class and_the_server_reports_an_exception : when_administrator_is_required.given.an_administrative_command_context
{
    const string ServerDetail = "Internal command failure detail";
    readonly Guid _correlationId = Guid.NewGuid();
    int _result;

    void Establish() => AddUserAnswers(new CommandResult
    {
        IsAuthorized = false,
        CorrelationId = _correlationId,
        ExceptionMessages = [ServerDetail]
    });

    async Task Because() => _result = await AddUser();

    [Fact] void should_exit_with_a_server_error() => _result.ShouldEqual(ExitCodes.ServerError);
    [Fact] void should_report_that_the_command_failed() => _error.ToString().ShouldContain("could not complete the command");
    [Fact] void should_include_the_correlation_id() => _error.ToString().ShouldContain(_correlationId.ToString());
    [Fact] void should_not_expose_server_error_details() => _error.ToString().ShouldNotContain(ServerDetail);
    [Fact] void should_keep_the_administrator_hint() => _error.ToString().ShouldContain("cratis chronicle login");
}
