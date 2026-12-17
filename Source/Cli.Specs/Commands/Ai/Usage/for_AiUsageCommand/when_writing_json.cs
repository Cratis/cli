// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageCommand;

[Collection(CliSpecsCollection.Name)]
public class when_writing_json : Specification
{
    const string Home = "/home/spec-user";
    const string Prompt = "PRIVATE-PROMPT-TEXT";
    const string Arguments = "PRIVATE-TOOL-ARGUMENT-TEXT";
    const string Output = "PRIVATE-TOOL-OUTPUT-TEXT";
    const string KnownSecret = "s3cr3t-known-value-123";
    static readonly string _token = "ghp_" + new string('a', 36);
    string _root;
    AiSessionScan _scan;
    string _output;
    JsonDocument _document;

    void Establish()
    {
        _root = Directory.CreateTempSubdirectory("cli-usage-privacy-spec-").FullName;
        File.WriteAllLines(Path.Combine(_root, "private.jsonl"),
        [
            $$$$$"""{"type":"session","id":"decdfece-bae1-498d-a8c4-54488bf2065e","cwd":"{{{{{Home}}}}}/repos/.worktrees/l235-x"}""",
            $$$$$"""{"type":"message","message":{"role":"user","content":"{{{{{Prompt}}}}}"}}""",
            $$$$$"""{"type":"message","message":{"role":"assistant","model":"fixture-{{{{{KnownSecret}}}}}","content":[{"type":"toolCall","name":"bash","arguments":{"command":"{{{{{Arguments}}}}} {{{{{_token}}}}} {{{{{KnownSecret}}}}}"}},{"type":"toolCall","name":"{{{{{_token}}}}}","arguments":{}},{"type":"toolCall","name":"invalid tool name","arguments":{}}]}}""",
            $$$$$"""{"type":"message","message":{"role":"toolResult","toolName":"bash","content":[{"type":"text","text":"{{{{{Output}}}}} {{{{{_token}}}}} {{{{{KnownSecret}}}}}"}]}}"""
        ]);
        _scan = AiSessionLogs.Scan(_root, null, [new PiSessionLogReader()], new(Home, [KnownSecret]), 5);
    }

    void Because()
    {
        using var output = new StringWriter();
        var previousOutput = Console.Out;
        try
        {
            Console.SetOut(output);
            AiUsageCommand.Write("json", AiUsageReport.From(_scan, includeSessions: true));
        }
        finally
        {
            Console.SetOut(previousOutput);
        }
        _output = output.ToString();
        _document = JsonDocument.Parse(_output);
    }

    void Destroy()
    {
        _document?.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact] void should_not_contain_prompt_text() => _output.ShouldNotContain(Prompt);
    [Fact] void should_not_contain_tool_argument_text() => _output.ShouldNotContain(Arguments);
    [Fact] void should_not_contain_tool_output_text() => _output.ShouldNotContain(Output);
    [Fact] void should_not_contain_a_token() => _output.ShouldNotContain(_token);
    [Fact] void should_not_contain_a_known_secret() => _output.ShouldNotContain(KnownSecret);
    [Fact] void should_not_contain_the_home_directory() => _output.ShouldNotContain(Home);
    [Fact] void should_show_the_cwd_relative_to_home() => Session.GetProperty("cwd").GetString().ShouldEqual("~/repos/.worktrees/l235-x");
    [Fact] void should_report_the_lane() => Session.GetProperty("lane").GetString().ShouldEqual("l235");
    [Fact] void should_bucket_invalid_tool_names() => Session.GetProperty("tools").EnumerateArray().Any(tool => tool.GetProperty("tool").GetString() == "(other)").ShouldBeTrue();

    JsonElement Session => _document.RootElement.GetProperty("sessions")[0];
}
