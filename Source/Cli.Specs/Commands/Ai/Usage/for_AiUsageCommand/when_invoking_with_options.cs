// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageCommand;

[Collection(CliSpecsCollection.Name)]
public class when_invoking_with_options : Specification
{
    string _root;
    int _exitCode;
    JsonDocument _document;

    void Establish()
    {
        _root = Directory.CreateTempSubdirectory("cli-usage-dispatch-spec-").FullName;
        File.WriteAllText(Path.Combine(_root, "older.jsonl"), """{"type":"session","id":"e44a7446-e699-4f69-a66e-638c5127abda","timestamp":"2026-09-30T23:59:59Z"}""");
        File.WriteAllText(Path.Combine(_root, "current.jsonl"), """{"type":"session","id":"9783fbed-13ea-4346-8fbd-b4b66e5f2eef","timestamp":"2026-10-01T00:00:00Z"}""");
    }

    async Task Because()
    {
        await using var output = new StringWriter();
        var previousOutput = Console.Out;
        try
        {
            Console.SetOut(output);
            string[] arguments = ["ai", "usage", "--path", _root, "--since", "2026-10-01", "--output", "json"];
            _exitCode = await CliApp.Create(args: arguments).RunAsync(arguments);
        }
        finally
        {
            Console.SetOut(previousOutput);
        }
        if (_exitCode == ExitCodes.Success)
        {
            _document = JsonDocument.Parse(output.ToString());
        }
    }

    void Destroy()
    {
        _document?.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact] void should_run_the_default_branch_command() => _exitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_filter_by_the_requested_start_date() => _document.RootElement.GetProperty("totals").GetProperty("sessions").GetInt32().ShouldEqual(1);
}
