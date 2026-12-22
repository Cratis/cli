// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Cli.Commands.LlmContext;

namespace Cratis.Cli.for_LlmContextCommand.when_describing_commands;

public class and_screenplay_generation_can_write_a_report : given.a_command_catalog
{
    JsonNode _option;

    void Because() => _option = CommandAt(LlmContextCommand.BuildDescriptorJson(), "screenplay generate")["options"]
        .AsArray().Single(_ => _["name"].GetValue<string>() == "--report-file");

    [Fact] void should_describe_a_string_option() => _option["type"].GetValue<string>().ShouldEqual("string");
}
