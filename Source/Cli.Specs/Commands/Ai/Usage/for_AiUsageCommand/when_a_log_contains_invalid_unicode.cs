// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageCommand;

[Collection(CliSpecsCollection.Name)]
public class when_a_log_contains_invalid_unicode : Specification
{
    string _root;
    int _exitCode;
    JsonDocument _report;

    void Establish()
    {
        _root = Directory.CreateTempSubdirectory("cli-usage-invalid-unicode-spec-").FullName;
        File.WriteAllText(Path.Combine(_root, "bad-type.jsonl"), """{"type":"\ud800","id":"4fdfc944-5065-45e8-891c-e4626a12bb67"}""");
        File.WriteAllText(Path.Combine(_root, "bad-id.jsonl"), """{"type":"session","id":"\ud800"}""");
        File.WriteAllText(Path.Combine(_root, "bad-cwd.jsonl"), """{"type":"session","id":"bf86dc9f-8604-4a78-b5d3-10f9fa49e1ae","cwd":"\ud800"}""");
        File.WriteAllLines(Path.Combine(_root, "valid-header.jsonl"),
        [
            """{"type":"session","id":"6f55e55e-c63b-4c7d-8d06-f8e516f94ad9"}""",
            """{"type":"\ud800"}""",
            """{"type":"message","message":{"role":"assistant","content":[{"type":"toolCall","name":"read","arguments":{"path":"\ud800"}}]}}""",
            """{"type":"message","message":{"role":"assistant","content":[{"type":"toolCall","id":"pr","name":"bash","arguments":{"command":"gh pr create"}}]}}""",
            """{"type":"message","message":{"role":"toolResult","toolCallId":"pr","content":[{"type":"text","text":"\ud800"}]}}""",
            """{"type":"message","message":{"role":"user"}}"""
        ]);
    }

    async Task Because()
    {
        await using var output = new StringWriter();
        var previousOutput = Console.Out;
        try
        {
            Console.SetOut(output);
            string[] arguments = ["ai", "usage", "--path", _root, "--sessions", "--output", "json"];
            _exitCode = await CliApp.Create(args: arguments).RunAsync(arguments);
        }
        finally
        {
            Console.SetOut(previousOutput);
        }
        if (_exitCode == ExitCodes.Success)
        {
            _report = JsonDocument.Parse(output.ToString());
        }
    }

    void Destroy()
    {
        _report?.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact] void should_print_the_report() => _exitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_count_headers_with_invalid_types_or_ids_as_unrecognized() => _report.RootElement.GetProperty("files").GetProperty("unrecognized").GetInt32().ShouldEqual(2);
    [Fact] void should_count_a_header_with_unreadable_metadata_as_unreadable() => _report.RootElement.GetProperty("files").GetProperty("unreadable").GetInt32().ShouldEqual(1);
    [Fact] void should_count_unreadable_body_lines_as_malformed() => _report.RootElement.GetProperty("files").GetProperty("malformedLines").GetInt32().ShouldEqual(3);
    [Fact] void should_read_the_messages_after_a_malformed_line() => _report.RootElement.GetProperty("sessions")[0].GetProperty("userMessages").GetInt32().ShouldEqual(1);
}
