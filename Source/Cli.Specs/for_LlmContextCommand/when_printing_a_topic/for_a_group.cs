// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Cli.Commands.LlmContext;

namespace Cratis.Cli.for_LlmContextCommand.when_printing_a_topic;

[Collection(CliSpecsCollection.Name)]
public class for_a_group : given.an_llm_context
{
    [Theory]
    [InlineData("chronicle")]
    [InlineData("CHRONICLE")]
    public async Task should_keep_the_group_and_its_inherited_options(string topic)
    {
        var (exitCode, output, error) = await Run("--topic", topic);

        exitCode.ShouldEqual(ExitCodes.Success);
        error.ShouldBeEmpty();
        var groups = Groups(output);
        GroupNames(groups).ShouldEqual(["chronicle"]);
        var catalog = LlmContextCommand.BuildDescriptorJson();
        var chronicle = Groups(catalog).Single(group => group["name"].GetValue<string>() == "chronicle");
        groups[0]["inheritedOptions"].AsArray().ShouldNotBeEmpty();
        JsonNode.DeepEquals(groups[0]["inheritedOptions"], chronicle["inheritedOptions"]).ShouldBeTrue();
        AllCommands(output).Keys.ToArray().ShouldEqual([.. AllCommands(catalog).Keys.Where(path => path.StartsWith("chronicle ", StringComparison.Ordinal))]);
    }
}
