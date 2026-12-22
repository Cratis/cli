// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;

namespace Cratis.Cli.for_GenerateScreenplayCommand.when_generating;

[Collection(CliSpecsCollection.Name)]
[PerFactSpecificationLifecycle]
public class and_printing_a_text_report : given.a_generate_screenplay_command_with_a_report_on_standard_output
{
    const string Detail = "[Source] needs review";

    void Establish()
    {
        var fingerprint = new GenerationReportFingerprint { Algorithm = "sha256", Version = 1, Value = "test" };
        GenerateWith(Report(CanonicalBytes) with
        {
            Report = new()
            {
                Fingerprints = new() { GeneratedSource = fingerprint, Realization = fingerprint },
                Observations = [new()
                {
                    Id = "observation",
                    Code = "GEN0001",
                    Severity = GenerationDiagnosticSeverity.Information,
                    Purpose = GenerationReportPurpose.Realization,
                    Category = GenerationReportCategory.Realization,
                    Disposition = GenerationReportDisposition.ReportOnly,
                    Producer = new() { Stage = GenerationReportStage.Lowering }
                }]
            },
            Presentation = [new() { ObservationId = "observation", Message = $"{Detail} ({_folder})" }]
        });
    }

    [Theory]
    [InlineData(OutputFormats.Table)]
    [InlineData(OutputFormats.Plain)]
    public async Task should_print_the_report_literally_without_the_target_folder(string format)
    {
        _settings.Output = format;

        (await Execute()).ShouldEqual(ExitCodes.Success);

        var output = _consoleOutput.ToString();
        output.ShouldContain(Detail);
        output.ShouldNotContain(_folder);
        output.ShouldNotContain("Screenplay generated");
        _standardOutput.ToArray().ShouldBeEmpty();
    }
}
