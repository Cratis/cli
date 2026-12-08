// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Cli.for_LlmContextCommand.when_printing_the_index;

[Collection(CliSpecsCollection.Name)]
public class as_json : given.an_llm_context
{
    [Theory]
    [InlineData("json")]
    [InlineData("json-compact")]
    public async Task should_list_every_group_and_root_command_within_the_index_budget(string format)
    {
        var (exitCode, output, error) = await Run("--index", "-o", format);

        exitCode.ShouldEqual(ExitCodes.Success);
        error.ShouldBeEmpty();
        (output.Length < 8_000).ShouldBeTrue();
        var index = JsonNode.Parse(output);
        GroupNames(index["groups"].AsArray()).ShouldEqual(TopLevelGroupNames());
        GroupNames(index["commands"].AsArray()).ShouldEqual(RootCommandNames());
    }
}
