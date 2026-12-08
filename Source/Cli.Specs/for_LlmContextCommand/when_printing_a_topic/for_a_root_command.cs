// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_LlmContextCommand.when_printing_a_topic;

[Collection(CliSpecsCollection.Name)]
public class for_a_root_command : given.an_llm_context
{
    (int ExitCode, string Output, string Error) _result;

    async Task Because() => _result = await Run("--topic", "init");

    [Fact] void should_exit_successfully() => _result.ExitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_have_no_errors() => _result.Error.ShouldBeEmpty();
    [Fact] void should_print_only_the_matching_root_command() => AllCommands(_result.Output).Keys.ToArray().ShouldEqual(["init"]);
}
