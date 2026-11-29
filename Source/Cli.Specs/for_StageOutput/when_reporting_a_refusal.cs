// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_StageOutput;

[Collection(CliSpecsCollection.Name)]
public class when_reporting_a_refusal : Specification
{
    TextWriter _previousError;
    StringWriter _error;

    void Establish()
    {
        _previousError = Console.Error;
        _error = new StringWriter();
        Console.SetError(_error);
    }

    void Because() => RunOutput.WriteRefusal(
        OutputFormats.JsonCompact,
        new("unsupported", "eventmodel", [
            new("Routing", "Register", "STAGE-ESM-030: Routes run only on the semantic engine."),
            new("Capture", "Import", "foreign events"),
            new("PlanIssue", "Register", "STAGE-ESM-015: Authorization of 'Register' combines or nests require anonymous; anonymous access must be the whole authorization.")
        ]),
        new() { Engine = "eventmodel" });

    [Fact] void should_report_the_routing_issue() => _error.ToString().ShouldContain("STAGE-ESM-030: Routes run only on the semantic engine.");
    [Fact] void should_report_the_capture_issue() => _error.ToString().ShouldContain("foreign events");
    [Fact] void should_name_the_actual_engine() => _error.ToString().ShouldContain("The model cannot run on the eventmodel engine");
    [Fact] void should_suggest_the_semantic_engine() => _error.ToString().ShouldContain("--engine semantic");

    [Fact]
    void should_preserve_the_plan_issue_even_when_its_code_is_also_a_body_warning_code()
    {
        var issue = JsonElement.Parse(_error.ToString()).GetProperty("issues")[2];
        issue.GetProperty("capability").GetString().ShouldEqual("PlanIssue");
        issue.GetProperty("artifact").GetString().ShouldEqual("Register");
        issue.GetProperty("details").GetString().ShouldEqual("STAGE-ESM-015: Authorization of 'Register' combines or nests require anonymous; anonymous access must be the whole authorization.");
    }

    void Destroy()
    {
        Console.SetError(_previousError);
        _error.Dispose();
    }
}
