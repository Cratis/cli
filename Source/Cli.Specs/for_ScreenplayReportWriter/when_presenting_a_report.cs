// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;

namespace Cratis.Cli.for_ScreenplayReportWriter;

public class when_presenting_a_report : Specification
{
    const string InternalId = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    static readonly GenerationReportFingerprint _fingerprint = new() { Algorithm = "sha256", Version = 1, Value = InternalId };
    static readonly GenerationReportIdentity _adapter = new() { Id = "marten", Version = "1.2.3" };
    static readonly GenerationReportProducerReference _producer = new() { Adapter = _adapter };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_present_observations_in_severity_order_without_target_or_home_folders(bool trailingSeparator)
    {
        var home = Path.Join(Path.GetPathRoot(AppContext.BaseDirectory), "home", "ann");
        var target = Path.Join(home, "project");
        var sibling = $"{home}a";
        var separator = Path.DirectorySeparatorChar;
        var result = new GenerationReportResult
        {
            Definition = new() { Source = "", Application = null!, Graph = null! },
            Producer = new() { Generation = "2.3.4", Screenplay = "3.4.5" },
            ReportBytes = _fingerprint,
            Report = new()
            {
                Fingerprints = new() { GeneratedSource = _fingerprint, Realization = _fingerprint },
                Adapters = [new()
                {
                    Id = _adapter.Id,
                    Version = _adapter.Version,
                    Disposition = GenerationReportDisposition.Represented,
                    Outcome = AdapterRunDisposition.Admitted,
                    SourceLanguage = AdapterSourceLanguage.CSharp,
                    Category = AdapterCategory.EventSourcing
                }],
                Facts = [Fact("fact-1"), Fact("fact-2")],
                Observations =
                [
                    Observation("GEN0001", GenerationDiagnosticSeverity.Warning),
                    Observation("GEN0002", GenerationDiagnosticSeverity.Error) with
                    {
                        Source = new()
                        {
                            Document = GenerationReportDocument.Authored,
                            File = new() { Project = "Billing", Path = "Slices/Charge.cs" },
                            StartLine = 17,
                            StartColumn = 2,
                            EndLine = 17,
                            EndColumn = 5
                        }
                    }
                ]
            },
            Presentation =
            [
                new() { ObservationId = "GEN0001", Message = "Warning detail" },
                new() { ObservationId = "GEN0002", Message = $"[Detail] {target}{separator}Code.cs (root: {target}) <{target}>|{target}|\nsem1:{InternalId}" },
                new() { ObservationId = "GEN0002", Message = $"Read {home}{separator}config (root: {home}), not {sibling}{separator}config" }
            ]
        };

        var suffix = trailingSeparator ? separator.ToString() : string.Empty;
        var lines = ScreenplayReportWriter.TextFor(result, target + suffix, home + suffix).ToArray();
        var text = string.Join('\n', lines);

        text.ShouldContain(GenerationReport.CurrentSchemaVersion);
        text.ShouldContain(result.Producer.Generation);
        text.ShouldContain(result.Producer.Screenplay);
        text.ShouldContain(_fingerprint.Value);
        text.ShouldContain($"{_adapter.Id} {_adapter.Version}: {nameof(AdapterRunDisposition.Admitted)}");
        text.ShouldContain($"{nameof(GenerationReportDisposition.Represented)}: 2");
        text.ShouldNotContain(target);
        text.Replace(sibling, "", StringComparison.Ordinal).ShouldNotContain(home);

        var errorIndex = Array.FindIndex(lines, line => line.Contains("GEN0002", StringComparison.Ordinal));
        var warningIndex = Array.FindIndex(lines, line => line.Contains("GEN0001", StringComparison.Ordinal));
        lines[errorIndex].ShouldContain("Billing/Slices/Charge.cs:17");
        lines[errorIndex].ShouldContain(nameof(GenerationDiagnosticSeverity.Error));
        lines[errorIndex].ShouldContain(nameof(GenerationReportDisposition.ReportOnly));
        (warningIndex - errorIndex).ShouldEqual(3);
        lines[errorIndex + 1].ShouldContain($"[Detail] .{separator}Code.cs");
        lines[errorIndex + 1].ShouldNotContain(InternalId);
        lines[errorIndex + 1].ShouldNotContain("\n");
        lines[errorIndex + 2].ShouldContain($"~{separator}config");
        lines[errorIndex + 2].ShouldContain($"{sibling}{separator}config");
        lines[warningIndex + 1].ShouldContain("Warning detail");
    }

    static GenerationReportObservation Observation(string code, GenerationDiagnosticSeverity severity) => new()
    {
        Id = code,
        Code = code,
        Severity = severity,
        Disposition = GenerationReportDisposition.ReportOnly,
        Purpose = GenerationReportPurpose.Realization,
        Category = GenerationReportCategory.Realization,
        Producer = _producer
    };

    static GenerationReportFact Fact(string id) => new()
    {
        Id = id,
        Subject = "Charge",
        Family = "event",
        Origin = GenerationReportFactOrigin.Direct,
        Purpose = GenerationReportPurpose.Realization,
        Disposition = GenerationReportDisposition.Represented,
        Producer = _producer,
        Evidence = new() { Adapter = _adapter, Strength = EvidenceStrength.Exact }
    };
}
