// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_RunCommand.when_running;

[Collection(CliSpecsCollection.Name)]
public class with_detach_and_refusals_in_the_status : given.a_serving_stage
{
    int _result;
    string _output;

    async Task Establish()
    {
        _statusBody = "{\"state\":\"ready\",\"engine\":\"semantic\",\"refusals\":[{\"kind\":\"command\",\"artifact\":\"sem1:a\",\"capability\":\"clock\",\"details\":\"STAGE-ESM-016: not executed\",\"name\":\"RegisterProject\"}]}";
        if (OperatingSystem.IsWindows()) return;
        var pipe = Path.Combine(_tools, "stop-pipe");
        await File.WriteAllTextAsync(
            Path.Combine(_tools, "docker"),
            $"#!/bin/sh\nprintf '%s\\n' \"$@\" >> '{_dockerArguments}'\n" +
            $"case \"$1\" in\nrun) printf '%s\\n' 'cratis-container-id' ;;\nlogs) printf '%s\\n' 'Application started'; read stopped < '{pipe}' ;;\n" +
            "stop) exit 0 ;;\nps) exit 0 ;;\nesac\n");
    }

    async Task Because()
    {
        if (OperatingSystem.IsWindows()) return;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var output = new StringWriter();
        var previous = Console.Out;
        try
        {
            Console.SetOut(output);
            _result = await new RunCommand().ExecuteAsync(null!, new RunSettings { Path = _folder, Port = _port, Output = OutputFormats.JsonCompact, Detach = true }, deadline.Token);
            _output = output.ToString();
        }
        finally
        {
            Console.SetOut(previous);
        }
    }

    [Unix.Fact] void should_still_succeed_because_the_refusals_do_not_block() => _result.ShouldEqual(ExitCodes.Success);

    [Unix.Fact]
    void should_include_each_refusal_in_the_json()
    {
        using var json = JsonDocument.Parse(_output);
        var refusals = json.RootElement.GetProperty("refusals");
        refusals.GetArrayLength().ShouldEqual(1);
        refusals[0].GetProperty("capability").GetString().ShouldEqual("clock");
    }
}
