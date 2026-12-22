// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_GenerateScreenplayCommand.when_generating;

public class and_reporting_would_conflict_with_stdout : Specification
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("MyApp.play", true)]
    public void should_reject_the_settings(string? file, bool quiet) => new GenerateScreenplaySettings
    {
        Report = true,
        File = file,
        Quiet = quiet,
        Output = OutputFormats.Plain
    }.Validate().Successful.ShouldBeFalse();
}
