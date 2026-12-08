// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RenderCommand.when_summarizing;

[Collection(CliSpecsCollection.Name)]
[PerFactSpecificationLifecycle]
public class a_missing_input_with_the_summary_option : given.a_check_command
{
    [Theory]
    [InlineData(OutputFormats.Plain)]
    [InlineData(OutputFormats.Auto)]
    public async Task should_report_the_error_exactly_as_without_the_summary_option(string format)
    {
        _settings.Output = format;
        _settings.Path = "Missing/MyApp.play";

        var without = await Capture();
        _settings.Summary = true;
        var with = await Capture();

        with.ExitCode.ShouldEqual(ExitCodes.NotFound);
        with.Stdout.ShouldEqual(without.Stdout);
        with.Stderr.ShouldEqual(without.Stderr);
    }
}
