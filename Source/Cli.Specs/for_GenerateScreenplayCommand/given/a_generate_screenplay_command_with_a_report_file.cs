// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Generation;
using CliGenerationOptions = Cratis.Cli.Commands.Screenplay.ScreenplayGenerationOptions;

namespace Cratis.Cli.for_GenerateScreenplayCommand.given;

public class a_generate_screenplay_command_with_a_report_file : a_generate_screenplay_command
{
    protected const string PreviousReport = "previous report";
    protected static readonly ImmutableArray<byte> CanonicalBytes = [.. "{\"schema\":\"0.3\"}\n"u8];

    protected string _reportPath;
    protected StringWriter _standardError;
    TextWriter _previousError;

    void Establish()
    {
        _settings.ReportFile = Path.Combine("reports", "MyApp.json");
        _reportPath = Path.Combine(_folder, _settings.ReportFile);
        _previousError = Console.Error;
        _standardError = new StringWriter();
        Console.SetError(_standardError);
    }

    protected void SavePreviousReport()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_reportPath)!);
        File.WriteAllText(_reportPath, PreviousReport);
    }

    protected void GenerateWith(GenerationReportResult? report, params ScreenplayDiagnostic[] diagnostics) =>
        _generation.Generate(Arg.Any<string>(), Arg.Any<CliGenerationOptions>(), Arg.Any<Action<string>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(new GeneratedScreenplay(GeneratedSource, diagnostics)
            {
                Report = call.Arg<CliGenerationOptions>().IncludeReport ? report : null
            }));

    protected static GenerationReportResult Report(ImmutableArray<byte> bytes, params GenerationDiagnostic[] refusals) => new()
    {
        CanonicalBytes = bytes,
        Refusals = [.. refusals],
        Definition = new() { Source = GeneratedSource, Application = null!, Graph = null! },
        Producer = new() { Generation = "0.0.0", Screenplay = "0.0.0" },
        Presentation = [new() { ObservationId = "observation", Message = "Display message, not canonical report content" }]
    };

    void Destroy()
    {
        Console.SetError(_previousError);
        _standardError.Dispose();
    }
}
