// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunCommand.when_verifying;

[Collection(CliSpecsCollection.Name)]
public class with_a_healthy_model : given.a_verifying_stage
{
    Task Because() => Verify(new RunSettings
    {
        VerifyCommand = "RegisterProject",
        VerifyArguments = "{\"code\":\"abc\"}",
        VerifyQuery = "ProjectByCode",
        VerifyParameters = "{\"code\":\"abc\"}"
    });

    [Unix.Fact] void should_succeed() => _result.ShouldEqual(ExitCodes.Success);
    [Unix.Fact] void should_report_ok_without_a_failed_step() => (Report.GetProperty("ok").GetBoolean() && !Report.TryGetProperty("failedStep", out _)).ShouldBeTrue();
    [Unix.Fact] void should_pass_every_step_in_order() => string.Join(',', Steps.Select(step => $"{step.Key}:{step.Value}")).ShouldEqual("settings:passed,compile:passed,admission:passed,ready:passed,specs:passed,smoke:passed,stop:passed");
    [Unix.Fact] void should_send_the_command_body_to_the_command() => Received["/api/c"].ShouldEqual("{\"code\":\"abc\"}");
    [Unix.Fact] void should_send_the_parameters_in_the_query_string() => Received["/api/q"].ShouldEqual("?code=abc");
    [Unix.Fact] void should_stop_the_container() => DockerArguments.ShouldContain("stop");
}
