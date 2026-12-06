// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.Recommendations;

namespace Cratis.Cli.for_ListRecommendationsCommand;

public class when_the_query_returns_no_recommendations : given.a_list_recommendations_command
{
    int _result;

    async Task Because() => _result = await Execute(QueryResult<IEnumerable<RecommendationDetailsResponse>>.Success(Guid.Empty, []));

    [Fact] void should_succeed() => _result.ShouldEqual(ExitCodes.Success);
    [Fact] void should_write_an_empty_json_array() => _output.ToString().Trim().ShouldEqual("[]");
    [Fact] void should_not_write_an_error() => _error.ToString().ShouldBeEmpty();
}
