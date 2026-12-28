// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MarkedScenarioValues = Cratis.Arc.Screenplay.MarkedScenarioValues;

namespace Cratis.Cli.for_CritterStackScreenplayGeneration.when_generating;

public class and_marked_scenario_values_are_requested : given.a_marten_application_built_from_source
{
    [Theory]
    [InlineData(ScreenplayProviders.Marten)]
    [InlineData(ScreenplayProviders.CritterStack)]
    public void should_warn_that_the_policy_did_not_apply(string provider)
    {
        var result = CritterStackScreenplayGeneration.GenerateFrom(
            Loaded,
            "/workspace/Banking/Banking.csproj",
            ScreenplayGenerationOptions.Default with
            {
                Provider = provider,
                MarkedScenarioValues = MarkedScenarioValues.LeaveOut
            });

        var warning = result.Diagnostics.Single(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnsupportedGenerationOption);
        warning.Message.ShouldContain("--marked-scenario-values");
        warning.Severity.ShouldEqual(ScreenplayDiagnosticSeverity.Warning);
        result.Source.ShouldNotBeEmpty();
    }
}
