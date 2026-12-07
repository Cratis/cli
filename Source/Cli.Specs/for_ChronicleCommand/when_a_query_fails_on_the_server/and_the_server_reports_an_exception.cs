// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.Security;

namespace Cratis.Cli.for_ChronicleCommand.when_a_query_fails_on_the_server;

public class and_the_server_reports_an_exception : when_administrator_is_required.given.an_administrative_command_context
{
    const string ServerDetail = "Internal user query detail";
    const string ValidationDetail = "Internal user query validation detail";
    const string UnsuccessfulRow = "user-from-an-unsuccessful-query";
    readonly Guid _correlationId = Guid.NewGuid();
    int _result;

    void Establish() => AllUsersAnswers(new QueryResult<IEnumerable<UserResponse>>
    {
        IsAuthorized = true,
        CorrelationId = _correlationId,
        ExceptionMessages = [ServerDetail],
        ValidationResults = [new() { Message = ValidationDetail }],
        Data = [new() { Username = UnsuccessfulRow }]
    });

    async Task Because() => _result = await ListUsers();

    [Fact] void should_exit_with_a_server_error() => _result.ShouldEqual(ExitCodes.ServerError);
    [Fact] void should_not_write_a_success_response() => _output.ToString().ShouldBeEmpty();
    [Fact] void should_report_that_the_query_failed() => _error.ToString().ShouldContain("could not complete the query");
    [Fact] void should_include_the_correlation_id() => _error.ToString().ShouldContain(_correlationId.ToString());
    [Fact] void should_not_expose_server_error_details() => _error.ToString().ShouldNotContain(ServerDetail);
    [Fact] void should_not_expose_validation_details() => _error.ToString().ShouldNotContain(ValidationDetail);
    [Fact] void should_not_expose_unsuccessful_rows() => _error.ToString().ShouldNotContain(UnsuccessfulRow);
}
