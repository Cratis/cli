// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_RunCommand.when_verifying;

/// <summary>
/// Invalid verify settings, entered the way a terminal does, are reported inside the one report and never reach Docker.
/// </summary>
[Collection(CliSpecsCollection.Name)]
public class with_invalid_settings : given.a_run_command
{
    [Theory]
    [InlineData("--detach")]
    [InlineData("--engine", "eventmodel")]
    [InlineData("--verify-command", "x", "--verify-args", "[1]")]
    [InlineData("--packages", "a")]
    [InlineData("--package-set", "missing.json")]
    public async Task should_fail_the_settings_step_with_exit_5(params string[] arguments)
    {
        var stdout = Console.Out;
        await using var output = new StringWriter();
        int result;
        try
        {
            Console.SetOut(output);
            result = await Run([_folder, "--verify", .. arguments]);
        }
        finally
        {
            Console.SetOut(stdout);
        }

        result.ShouldEqual(ExitCodes.ValidationError);
        using var report = JsonDocument.Parse(output.ToString());
        report.RootElement.GetProperty("failedStep").GetString().ShouldEqual("settings");
        DockerArguments.ShouldBeEmpty();
    }
}
