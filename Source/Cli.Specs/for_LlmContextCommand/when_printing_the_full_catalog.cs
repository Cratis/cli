// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.LlmContext;

namespace Cratis.Cli.for_LlmContextCommand;

[Collection(CliSpecsCollection.Name)]
public class when_printing_the_full_catalog : given.an_llm_context
{
    (int ExitCode, string Output, string Error) _defaultMode;
    (int ExitCode, string Output, string Error) _explicitMode;

    async Task Because()
    {
        _defaultMode = await Run();
        _explicitMode = await Run("--full", "-o", "plain");
    }

    [Fact] void should_print_the_complete_catalog_by_default() => _defaultMode.Output.ShouldEqual(LlmContextCommand.BuildDescriptorJson() + Environment.NewLine);
    [Fact] void should_exit_successfully() => _defaultMode.ExitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_have_no_errors() => _defaultMode.Error.ShouldBeEmpty();
    [Fact] void should_print_the_same_catalog_with_the_full_option() => _explicitMode.ShouldEqual(_defaultMode);
}
