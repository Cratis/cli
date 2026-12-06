// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.Recommendations;
using Cratis.Cli.Commands.Chronicle.Recommendations;
using Cratis.Cli.given;

namespace Cratis.Cli.for_ListRecommendationsCommand.given;

[Collection(CliSpecsCollection.Name)]
public class a_list_recommendations_command : Specification
{
    protected StringWriter _output;
    protected StringWriter _error;
    IServices _services;
    TextWriter _previousOutput;
    TextWriter _previousError;

    void Establish()
    {
        _services = Substitute.For<IServices>();
        _previousOutput = Console.Out;
        _previousError = Console.Error;
        _output = new StringWriter();
        _error = new StringWriter();
        Console.SetOut(_output);
        Console.SetError(_error);
    }

    void Destroy()
    {
        Console.SetOut(_previousOutput);
        Console.SetError(_previousError);
        _output.Dispose();
        _error.Dispose();
    }

    protected Task<int> Execute(QueryResult<IEnumerable<RecommendationDetailsResponse>> response)
    {
        _services.Recommendations.GetRecommendations(Arg.Any<GetRecommendationsRequest>()).Returns(response);
        return new ListRecommendationsCommandForSpecs().Execute(_services, new EventStoreSettings { EventStore = "store", Namespace = "tenant" });
    }

    sealed class ListRecommendationsCommandForSpecs : ListRecommendationsCommand
    {
        public Task<int> Execute(IServices services, EventStoreSettings settings) => ExecuteCommandAsync(services, settings, OutputFormats.Json);
    }
}
