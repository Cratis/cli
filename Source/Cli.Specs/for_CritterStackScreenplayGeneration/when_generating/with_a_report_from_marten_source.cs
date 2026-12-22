// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_CritterStackScreenplayGeneration.when_generating;

public class with_a_report_from_marten_source : given.a_marten_application_built_from_source
{
    const string ProjectPath = "/workspace/Banking/Banking.csproj";
    GeneratedScreenplay _withReport = null!;
    GeneratedScreenplay _withoutReport = null!;

    async Task Because()
    {
        var loaded = Loaded with
        {
            ProjectSources = [ProjectSource],
            ProjectProvenance = [new ScreenplayProjectProvenance(ProjectName, "net10.0", [new ResolvedScreenplayPackage("Marten", "9.20.1")], [], [])]
        };
        var generation = new ProviderScreenplayGeneration([new MartenSourceProvider()], (_, _, _, _) => Task.FromResult(loaded));
        var options = ScreenplayGenerationOptions.Default with { Provider = ScreenplayProviders.Marten };
        var cancellationToken = TestContext.Current.CancellationToken;

        _withoutReport = await generation.Generate(ProjectPath, options, _ => { }, cancellationToken);
        _withReport = await generation.Generate(ProjectPath, options with { IncludeReport = true }, _ => { }, cancellationToken);
    }

    [Fact] void should_produce_canonical_report_bytes() => _withReport.Report!.CanonicalBytes.IsDefaultOrEmpty.ShouldBeFalse();
    [Fact] void should_produce_the_same_play_source() => _withReport.Source.ShouldEqual(_withoutReport.Source);
    [Fact] void should_not_produce_a_report_without_the_option() => _withoutReport.Report.ShouldBeNull();
}
