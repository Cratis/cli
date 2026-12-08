// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Cli.Commands.GetStarted;

namespace Cratis.Cli.for_GetStartedCommand;

[Collection(CliSpecsCollection.Name)]
public class when_no_configuration_exists : given.a_temp_config_directory
{
    int _result;
    JsonElement _routes;

    async Task Because()
    {
        var output = new StringWriter();
        var previous = Console.Out;
        Console.SetOut(output);
        try
        {
            _result = await ((ICommand<ChronicleSettings>)new GetStartedCommand()).ExecuteAsync(
                new CommandContext([], Substitute.For<IRemainingArguments>(), "get-started", null),
                new ChronicleSettings { Output = OutputFormats.JsonCompact },
                CancellationToken.None);
        }
        finally
        {
            Console.SetOut(previous);
        }

        _routes = JsonElement.Parse(output.ToString()).GetProperty("routes");
    }

    [Fact] void should_succeed() => _result.ShouldEqual(ExitCodes.Success);
    [Fact] void should_list_the_modeling_route() => _routes.GetProperty("model").GetString().ShouldEqual("cratis screenplay guide");
    [Fact] void should_list_the_run_route() => _routes.GetProperty("run").GetString().ShouldEqual("cratis run <model.play>");
    [Fact] void should_list_the_chronicle_route() => _routes.GetProperty("chronicle").GetString().ShouldEqual("cratis chronicle event-stores list");
}
