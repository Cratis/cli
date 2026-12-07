// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Commands;

namespace Cratis.Cli.for_ChronicleCommand.when_a_command_fails_on_the_server;

public class and_the_server_reports_an_exception_without_a_correlation_id : when_administrator_is_required.given.an_administrative_command_context
{
    void Establish() => AddUserAnswers(new CommandResult { IsAuthorized = true, ExceptionMessages = ["Internal command failure detail"] });

    Task Because() => AddUser();

    [Fact] void should_report_that_the_command_failed() => _error.ToString().ShouldContain("could not complete the command");
    [Fact] void should_not_mention_a_correlation_id() => _error.ToString().ShouldNotContain("Correlation ID");
}
