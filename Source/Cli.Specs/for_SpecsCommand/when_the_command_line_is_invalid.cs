// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_SpecsCommand;

public class when_the_command_line_is_invalid : given.a_model_with_specifications
{
    [Theory]
    [InlineData("specs", "--unknown")]
    [InlineData("specs", ".", "unexpected")]
    [InlineData("specs", "--filter", "first", "--filter", "second")]
    [InlineData("specs", "--format", "JSON")]
    [InlineData("specs", "--format", "yaml")]
    [InlineData("specs", "--format", "text", "-o", "json")]
    [InlineData("specs", "-o", "yaml")]
    [InlineData("specs", "--format")]
    public async Task should_refuse_without_a_report(params string[] arguments)
    {
        var outcome = await Run(arguments);

        outcome.ExitCode.ShouldEqual(2);
        outcome.Text.ShouldBeEmpty();
        outcome.Error.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task should_refuse_a_path_that_is_neither_a_model_folder_nor_a_play_file()
    {
        var notAModel = Write("notes.txt", "not a model");

        var outcome = await Run("specs", notAModel);

        outcome.ExitCode.ShouldEqual(2);
        outcome.Text.ShouldBeEmpty();
        outcome.Error.ShouldContain("must be an existing .play file or directory");
    }
}
