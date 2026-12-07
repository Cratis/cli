// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunCommand.when_verifying;

[Collection(CliSpecsCollection.Name)]
public class with_a_model_that_does_not_compile : given.a_verifying_stage
{
    async Task Because()
    {
        if (OperatingSystem.IsWindows()) return;
        await File.WriteAllTextAsync(Path.Combine(_folder, "application.play"), Model.Replace("      event ProjectRegistered\n        code ProjectCode", "      event ProjectRegistered\n        code NoSuchConcept", StringComparison.Ordinal));
        await Verify(new RunSettings());
    }

    [Unix.Fact] void should_refuse_the_model() => _result.ShouldEqual(ExitCodes.ValidationError);
    [Unix.Fact] void should_fail_the_compile_step() => Report.GetProperty("failedStep").GetString().ShouldEqual("compile");
    [Unix.Fact] void should_report_the_diagnostics() => Report.GetProperty("steps")[1].GetProperty("diagnostics").GetProperty("errors").GetInt32().ShouldBeGreaterThan(0);
    [Unix.Fact] void should_not_start_a_container() => DockerArguments.ShouldNotContain("run");
}
