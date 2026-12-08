// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunCommand.when_verifying;

/// <summary>
/// Whatever way the Stage reports an artifact it does not execute, the model is refused at the ready step and the sandbox is stopped.
/// </summary>
[Collection(CliSpecsCollection.Name)]
public class with_a_refused_model : given.a_verifying_stage
{
    const string RefusalInStatus = "{\"state\":\"ready\",\"engine\":\"semantic\",\"refusals\":[{\"kind\":\"command\",\"artifact\":\"sem1:a\",\"capability\":\"clock\",\"details\":\"STAGE-ESM-016: not executed\"}]}";
    const string UnsupportedEntry = "{\"engine\":\"semantic\",\"entries\":[{\"status\":\"unsupported\",\"artifact\":\"sem1:a\",\"capability\":\"clock\",\"details\":\"STAGE-ESM-016: not executed\",\"kind\":\"command\"}]}";

    [Theory]
    [InlineData(RefusalInStatus, "{\"engine\":\"semantic\",\"entries\":[]}", 200, ExitCodes.ValidationError, "ready")]
    [InlineData("{\"state\":\"ready\",\"engine\":\"semantic\"}", UnsupportedEntry, 200, ExitCodes.ValidationError, "ready")]
    [InlineData("{\"state\":\"ready\",\"engine\":\"semantic\"}", "not json", 200, ExitCodes.ServerError, "ready")]
    [InlineData("{\"state\":\"ready\",\"engine\":\"semantic\"}", "", 500, ExitCodes.ServerError, "ready")]
    public async Task should_fail_the_ready_step_and_still_stop(string status, string admission, int admissionCode, int exitCode, string failedStep)
    {
        if (OperatingSystem.IsWindows()) return;
        _statusBody = status;
        _admissionBody = admission;
        _admissionCode = admissionCode;
        await Verify(new RunSettings());

        _result.ShouldEqual(exitCode);
        Report.GetProperty("failedStep").GetString().ShouldEqual(failedStep);
        Steps["stop"].ShouldEqual("passed");
        Steps["specs"].ShouldEqual("skipped");
        DockerArguments.ShouldContain("stop");
    }
}
