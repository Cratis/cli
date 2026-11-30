// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_UpdateInstallSource;

public class when_given_an_invalid_version : Specification
{
    [Theory]
    [InlineData("1.2.3 --source other")]
    [InlineData("[1.0.0,2.0.0)")]
    [InlineData("1.2.*")]
    [InlineData("")]
    [InlineData(" ")]
    async Task should_reject_the_version_without_launching(string targetVersion)
    {
        var exitCode = await CliUpdate.RunDotNetToolUpdate(targetVersion, null, _ => throw new InvalidOperationException("Unexpected process launch"));
        exitCode.ShouldEqual(ExitCodes.ValidationError);
    }
}
