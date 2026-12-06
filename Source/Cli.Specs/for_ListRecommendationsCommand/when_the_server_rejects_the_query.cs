// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.Recommendations;

namespace Cratis.Cli.for_ListRecommendationsCommand;

public class when_the_server_rejects_the_query : given.a_list_recommendations_command
{
    const string ServerDetail = "Internal recommendation query detail";
    const string UnsuccessfulRow = "Recommendation from an unsuccessful query";
    readonly Guid _correlationId = Guid.NewGuid();
    int _result;

    async Task Because() => _result = await Execute(new QueryResult<IEnumerable<RecommendationDetailsResponse>>
    {
        CorrelationId = _correlationId,
        ExceptionMessages = [ServerDetail],
        Data = [new() { Name = UnsuccessfulRow }]
    });

    [Fact] void should_exit_with_a_server_error() => _result.ShouldEqual(ExitCodes.ServerError);
    [Fact] void should_not_write_a_success_response() => _output.ToString().ShouldBeEmpty();
    [Fact] void should_explain_the_failed_operation() => _error.ToString().ShouldContain("Could not list recommendations.");
    [Fact] void should_include_the_correlation_id() => _error.ToString().ShouldContain(_correlationId.ToString());
    [Fact] void should_not_expose_server_error_details() => _error.ToString().ShouldNotContain(ServerDetail);
    [Fact] void should_not_expose_unsuccessful_rows() => _error.ToString().ShouldNotContain(UnsuccessfulRow);
}
