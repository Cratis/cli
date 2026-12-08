// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_LlmContextCommand.when_printing_the_index;

[Collection(CliSpecsCollection.Name)]
public class as_text : given.an_llm_context
{
    (int ExitCode, string Output, string Error) _result;

    async Task Because() => _result = await Run("--index", "-o", "plain");

    [Fact]
    void should_list_every_group_and_root_command_within_the_index_budget()
    {
        _result.ExitCode.ShouldEqual(ExitCodes.Success);
        _result.Error.ShouldBeEmpty();
        (_result.Output.Length < 8_000).ShouldBeTrue();
        var names = _result.Output.Split(Environment.NewLine).Select(line => line.Split(' ', 2)[0]).ToArray();
        foreach (var name in TopLevelGroupNames().Concat(RootCommandNames()))
        {
            names.ShouldContain(name);
        }

        _result.Output.ShouldContain("cratis screenplay guide");
        _result.Output.ShouldContain("cratis llm-context --topic");
        _result.Output.ShouldContain("cratis llm-context --full");
    }
}
