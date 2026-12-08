// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_StopCommand.when_stopping;

[Collection(CliSpecsCollection.Name)]
public class with_a_sandbox_that_survives_docker_stop : given.a_docker_with_sandboxes
{
    public static bool NonWindows => !OperatingSystem.IsWindows();

    [Theory(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))]
    [InlineData(":")]
    [InlineData("mark_exited")]
    [InlineData("exec /bin/sleep 10")]
    public async Task should_remove_the_sandbox_and_report_it_stopped(string gracefulStop)
    {
        InstallDocker(0, gracefulStop, "cratis-stage-aaa");
        await using var output = new StringWriter();
        var original = Console.Out;
        int result;
        try
        {
            Console.SetOut(output);
            result = await Stop();
        }
        finally
        {
            Console.SetOut(original);
        }

        SandboxWasRemoved.ShouldBeTrue();
        result.ShouldEqual(ExitCodes.Success);
        using var report = JsonDocument.Parse(output.ToString());
        report.RootElement.GetProperty("stopped")[0].GetString().ShouldEqual("cratis-stage-aaa");
    }
}
