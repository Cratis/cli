// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Cli.Commands.LlmContext;

namespace Cratis.Cli.for_LlmContextCommand.when_describing_commands;

public class and_screenplay_generation_can_write_a_report : given.a_command_catalog
{
    JsonArray _options;

    void Because() => _options = CommandAt(LlmContextCommand.BuildDescriptorJson(), "screenplay generate")["options"].AsArray();

    [Theory]
    [InlineData("--report-file", "string")]
    [InlineData("--report", "bool")]
    public void should_describe_the_option(string name, string type) => _options.Single(option => option["name"].GetValue<string>() == name)
        ["type"].GetValue<string>().ShouldEqual(type);
}
