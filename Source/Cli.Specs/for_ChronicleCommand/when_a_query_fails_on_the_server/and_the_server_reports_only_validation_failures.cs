// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.Security;

namespace Cratis.Cli.for_ChronicleCommand.when_a_query_fails_on_the_server;

public class and_the_server_reports_only_validation_failures : when_administrator_is_required.given.an_administrative_command_context
{
    const string ValidationDetail = "Internal application query validation detail";
    int _result;

    void Establish() => AllApplicationsAnswers(new QueryResult<IEnumerable<ApplicationResponse>>
    {
        IsAuthorized = true,
        ValidationResults = [new() { Message = ValidationDetail }]
    });

    async Task Because() => _result = await ListApplications();

    [Fact] void should_exit_with_a_server_error() => _result.ShouldEqual(ExitCodes.ServerError);
    [Fact] void should_not_write_a_success_response() => _output.ToString().ShouldBeEmpty();
    [Fact] void should_report_that_the_query_failed() => _error.ToString().ShouldContain("could not complete the query");
    [Fact] void should_not_expose_validation_details() => _error.ToString().ShouldNotContain(ValidationDetail);
}
