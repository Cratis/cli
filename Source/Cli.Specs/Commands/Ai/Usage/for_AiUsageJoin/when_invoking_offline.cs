// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin;

[Collection(CliSpecsCollection.Name)]
public class when_invoking_offline : Specification
{
    const string UnattributedId = "e44a7446-e699-4f69-a66e-638c5127abda";
    string _root;
    JsonDocument _summary;
    int _exitCode;
    bool _wroteCsv;

    void Establish()
    {
        _root = Directory.CreateTempSubdirectory("cli-usage-join-spec-").FullName;
        File.WriteAllText(Path.Combine(_root, "unattributed.jsonl"), $$"""{"type":"session","id":"{{UnattributedId}}","timestamp":"2026-10-19T09:00:00Z"}""");
    }

    async Task Because()
    {
        await using var stdout = new StringWriter(CultureInfo.InvariantCulture);
        var previous = Console.Out;
        var csv = Path.Combine(_root, "join.csv");
        string[] args = ["ai", "usage", "join", "--offline", "--path", _root, "--since", "2026-10-19", "--output", "json", "--csv", csv];
        try
        {
            Console.SetOut(stdout);
            _exitCode = await CliApp.Create(args: args).RunAsync(args, TestContext.Current.CancellationToken);
        }
        finally
        {
            Console.SetOut(previous);
        }
        if (_exitCode == ExitCodes.Success) _summary = JsonDocument.Parse(stdout.ToString());
        _wroteCsv = File.Exists(csv);
    }

    void Destroy()
    {
        _summary?.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact] void should_succeed_offline() => _exitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_write_the_requested_csv() => _wroteCsv.ShouldBeTrue();
    [Fact] void should_include_rows_in_json() => _summary.RootElement.GetProperty("rows").GetArrayLength().ShouldEqual(0);
    [Fact] void should_only_report_an_unattributed_count_by_default()
    {
        _summary.RootElement.GetProperty("unattributedSessions").GetInt32().ShouldEqual(1);
        _summary.RootElement.GetRawText().Contains(UnattributedId, StringComparison.Ordinal).ShouldBeFalse();
    }
}
