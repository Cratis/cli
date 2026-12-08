// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Cli.for_LlmContextCommand.when_printing_a_topic;

[Collection(CliSpecsCollection.Name)]
public class for_an_unknown_topic : given.an_llm_context
{
    [Theory]
    [InlineData("plain")]
    [InlineData("json")]
    public async Task should_report_known_groups_without_writing_a_catalog(string format)
    {
        var (exitCode, output, error) = await Run("--topic", "nosuch", "-o", format);

        exitCode.ShouldEqual(ExitCodes.ValidationError);
        output.ShouldBeEmpty();
        error.ShouldContain("chronicle");
        if (format == "json")
        {
            JsonNode.Parse(error)["error"].GetValue<string>().ShouldEqual(ExitCodes.ValidationErrorCode);
        }
    }
}
