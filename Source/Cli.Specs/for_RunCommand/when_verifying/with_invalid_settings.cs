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
    [InlineData(ExitCodes.ValidationError, "--detach")]
    [InlineData(ExitCodes.ValidationError, "--engine", "eventmodel")]
    [InlineData(ExitCodes.ValidationError, "--verify-command", "x", "--verify-args", "[1]")]
    [InlineData(ExitCodes.ValidationError, "--packages", "a")]
    [InlineData(ExitCodes.ValidationError, "--package-set", "invalid.json")]
    [InlineData(ExitCodes.NotFound, "--package-set", "missing.json")]
    public async Task should_fail_the_settings_step_without_reaching_docker(int exitCode, params string[] arguments)
    {
        await File.WriteAllTextAsync(Path.Combine(_folder, "invalid.json"), "{", TestContext.Current.CancellationToken);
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

        result.ShouldEqual(exitCode);
        using var report = JsonDocument.Parse(output.ToString());
        report.RootElement.GetProperty("failedStep").GetString().ShouldEqual("settings");
        report.RootElement.GetProperty("exitCode").GetInt32().ShouldEqual(exitCode);
        DockerArguments.ShouldBeEmpty();
    }
}
