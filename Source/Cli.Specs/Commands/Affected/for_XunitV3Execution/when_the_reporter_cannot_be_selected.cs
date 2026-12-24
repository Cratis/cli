// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Affected.for_XunitV3Execution;

public class when_the_reporter_cannot_be_selected : given.a_script_runner
{
    [Theory(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))]
    [InlineData(false, "")]
    [InlineData(true, "    * Project reporter")]
    async Task should_run_the_project_with_its_original_reporter(bool available, string additionalHelp)
    {
#pragma warning disable MA0136 // The repository checks out LF line endings, and these specs require a Unix shell.
        const string script = """
            if [ "$#" = '0' ]; then exit 7; fi
            exit 9
            """;
#pragma warning restore MA0136
        var code = await RunAsync(script, available, additionalHelp, TestContext.Current.CancellationToken);
        (code, Error.Trim().Split('\n').Length, Error.Contains("Fixture.csproj", StringComparison.Ordinal)).ShouldEqual((7, 1, true));
    }
}
