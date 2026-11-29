// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_StageOutput;

[Collection(CliSpecsCollection.Name)]
public class when_reporting_readiness : Specification
{
    TextWriter _previousOutput;
    StringWriter _output;

    void Establish()
    {
        _previousOutput = Console.Out;
        _output = new StringWriter();
        Console.SetOut(_output);
    }

    [Theory]
    [InlineData("semantic")]
    [InlineData("eventmodel")]
    [InlineData(null)]
    void should_include_only_a_reported_engine_in_json(string? engine)
    {
        RunOutput.WriteReady(OutputFormats.JsonCompact, new RunReadiness(new StageStartup("image"), "/models", StageEndpoints.For(9090, 35000), engine));
        using var json = JsonDocument.Parse(_output.ToString());
        json.RootElement.TryGetProperty("engine", out var value).ShouldEqual(engine is not null);
        if (engine is not null) value.GetString().ShouldEqual(engine);
    }

    [Fact]
    void should_name_the_reported_engine_in_plain_output()
    {
        RunOutput.WriteReady(OutputFormats.Plain, new RunReadiness(new StageStartup("image"), "/models", StageEndpoints.For(9090, 35000), "semantic"));
        _output.ToString().ShouldContain("engine\tsemantic");
    }

    [Fact]
    void should_strip_terminal_and_direction_controls_from_failure_text()
    {
        var startup = new StageStartup("image");
        startup.Observe("ERROR: a\u001b\u0085\u061c\u200e\u200f\u202a\u202b\u202c\u202d\u202e\u2066\u2067\u2068\u2069b");
        startup.Error.ShouldEqual("ab");
    }

    [Fact]
    void should_finish_plain_output_with_readiness_after_warnings()
    {
        var startup = new StageStartup("image");
        startup.Observe("event model 'a\u001bb' as event store 'c\u202ed'");
        RunOutput.WriteReady(OutputFormats.Plain, new RunReadiness(startup, "/models", StageEndpoints.For(9090, 35000)) { Warnings = [new("Command", "model", "STAGE-ESM-019")] });
        _output.ToString().ShouldContain("eventModel\tab");
        _output.ToString().ShouldContain("eventStore\tcd");
        _output.ToString().TrimEnd().EndsWith("status\tready", StringComparison.Ordinal).ShouldBeTrue();
    }

    void Destroy()
    {
        Console.SetOut(_previousOutput);
        _output.Dispose();
    }
}
