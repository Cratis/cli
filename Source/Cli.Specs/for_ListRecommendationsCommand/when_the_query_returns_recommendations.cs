// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.Recommendations;

namespace Cratis.Cli.for_ListRecommendationsCommand;

public class when_the_query_returns_recommendations : given.a_list_recommendations_command
{
    const string RecommendationName = "Rerun projection";
    int _result;

    async Task Because() => _result = await Execute(QueryResult<IEnumerable<RecommendationDetailsResponse>>.Success(
        Guid.Empty, [new() { Name = RecommendationName }]));

    [Fact] void should_succeed() => _result.ShouldEqual(ExitCodes.Success);
    [Fact] void should_not_write_an_error() => _error.ToString().ShouldBeEmpty();

    [Fact]
    void should_write_the_recommendation_as_json()
    {
        using var response = JsonDocument.Parse(_output.ToString());
        response.RootElement.EnumerateArray().Single().GetProperty("name").GetString().ShouldEqual(RecommendationName);
    }
}
