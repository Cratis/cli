// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunCommand.when_verifying;

[Collection(CliSpecsCollection.Name)]
public class with_a_failing_smoke_call : given.a_verifying_stage
{
    async Task Because()
    {
        _commandCode = 400;
        await Verify(new RunSettings { VerifyCommand = "RegisterProject" });
    }

    [Unix.Fact] void should_report_a_defect() => _result.ShouldEqual(ExitCodes.NotFound);
    [Unix.Fact] void should_fail_the_smoke_step() => Report.GetProperty("failedStep").GetString().ShouldEqual("smoke");
    [Unix.Fact] void should_still_stop_the_container() => Steps["stop"].ShouldEqual("passed");
}
