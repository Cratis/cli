// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Cli.Commands.LlmContext;

namespace Cratis.Cli.for_LlmContextCommand.when_printing_a_topic;

[Collection(CliSpecsCollection.Name)]
public class for_a_nested_path : given.an_llm_context
{
    [Theory]
    [InlineData("chronicle observers", "chronicle observers")]
    [InlineData(" Chronicle\t Observers  LIST ", "chronicle observers list")]
    public async Task should_limit_commands_and_output_advice_to_the_topic(string topic, string path)
    {
        var (exitCode, output, error) = await Run("--topic", topic, "-o", "plain");

        exitCode.ShouldEqual(ExitCodes.Success);
        error.ShouldBeEmpty();
        var catalog = LlmContextCommand.BuildDescriptorJson();
        var commands = AllCommands(catalog).Keys.Where(command => IsMatch(command, path)).ToArray();
        commands.ShouldNotBeEmpty();
        AllCommands(output).Keys.ToArray().ShouldEqual(commands);
        var advice = AdvicePaths(catalog).Where(command => IsMatch(command, path)).ToArray();
        advice.ShouldNotBeEmpty();
        AdvicePaths(output).ShouldEqual(advice);
    }

    static bool IsMatch(string command, string path) => command == path || command.StartsWith(path + " ", StringComparison.Ordinal);

    static string[] AdvicePaths(string catalog) => [.. JsonNode.Parse(catalog)["outputFormatGuidance"]["perCommand"].AsArray()
        .Select(advice => advice["command"].GetValue<string>())];
}
