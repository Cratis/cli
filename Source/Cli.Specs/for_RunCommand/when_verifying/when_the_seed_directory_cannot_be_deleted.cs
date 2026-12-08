// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunCommand.when_verifying;

public class when_the_seed_directory_cannot_be_deleted : Specification
{
    RunVerificationReport _report;

    async Task Because()
    {
        var state = new VerifyState(new RunSettings { Path = "." }, OutputFormats.JsonCompact)
        {
            SeedDirectory = new DirectoryInfo(Path.Combine(Path.GetTempPath(), $"cratis-spec-{Guid.NewGuid():N}"))
        };
        await state.Cleanup();
        _report = state.Report(TimeSpan.Zero, 300);
    }

    [Fact]
    void should_report_the_cleanup_failure_separately_from_the_verification_exit()
    {
        _report.ExitCode.ShouldEqual(ExitCodes.Success);
        _report.Steps.Single(step => step.Name == "stop").Diagnostics!.Items.Single().Code.ShouldEqual("seed-cleanup-unconfirmed");
    }
}
