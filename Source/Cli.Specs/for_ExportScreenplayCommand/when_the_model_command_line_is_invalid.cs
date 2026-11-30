// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.for_RenameScreenplayCommand.given;

namespace Cratis.Cli.for_ExportScreenplayCommand;

public class when_the_model_command_line_is_invalid : a_model_folder
{
    [Theory]
    [InlineData("export", "--scope")]
    [InlineData("export", "--unknown")]
    [InlineData("export", ".", ".")]
    [InlineData("export", "-o", "first.json", "--output", "second.json")]
    [InlineData("diff", ".")]
    [InlineData("diff", ".", ".", "--format", "JSON")]
    [InlineData("diff", ".", ".", "--format", "text", "-o", "json")]
    [InlineData("rename", "Projects")]
    [InlineData("rename", "Projects", "New", ".", "unexpected")]
    public async Task should_refuse_without_payload(params string[] args)
    {
        await Run(args);

        _exitCode.ShouldEqual(2);
        _output.ShouldBeEmpty();
        File.Exists(_catalog).ShouldBeFalse();
    }
}
