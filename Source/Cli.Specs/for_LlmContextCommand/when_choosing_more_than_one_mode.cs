// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Cli.for_LlmContextCommand;

[Collection(CliSpecsCollection.Name)]
public class when_choosing_more_than_one_mode : given.an_llm_context
{
    (int ExitCode, string Output, string Error) _result;

    async Task Because() => _result = await Run("--index", "--full", "-o", "json");

    [Fact] void should_exit_with_a_validation_error() => _result.ExitCode.ShouldEqual(ExitCodes.ValidationError);
    [Fact] void should_not_write_a_catalog() => _result.Output.ShouldBeEmpty();
    [Fact] void should_write_a_validation_error_to_stderr() => JsonNode.Parse(_result.Error)["error"].GetValue<string>().ShouldEqual(ExitCodes.ValidationErrorCode);
}
