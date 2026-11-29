// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_StageOutput;

[Collection(CliSpecsCollection.Name)]
public class when_reporting_body_warnings : Specification
{
    TextWriter _previousOutput;
    StringWriter _output;

    void Establish()
    {
        _previousOutput = Console.Out;
        _output = new StringWriter();
        Console.SetOut(_output);
    }

    void Because() => RunOutput.WriteReady(OutputFormats.JsonCompact, new RunReadiness(new StageStartup("image"), "/models", StageEndpoints.For(9090, 35000))
    {
        Warnings = [new RunSourceLocation(new DirectoryInfo("."), false).Translate(new("Command", "owner", "STAGE-ESM-019: Billing.play:7: CS0029"))]
    });

    [Fact] void should_keep_ready_status() => JsonElement.Parse(_output.ToString()).GetProperty("status").GetString().ShouldEqual("ready");
    [Fact] void should_include_a_group_with_the_authored_line() => JsonElement.Parse(_output.ToString()).GetProperty("warnings")[0].GetProperty("locations")[0].GetString().ShouldEqual($"{Path.GetFullPath("Billing.play")}:7");

    void Destroy()
    {
        Console.SetOut(_previousOutput);
        _output.Dispose();
    }
}
