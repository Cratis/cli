// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ScreenplayCompatibility.when_assessing;

public class and_the_provider_predates_the_current_fixture_pins : given.compatibility_evidence
{
    ScreenplayCompatibilityEvaluation _result;

    /// <summary>
    /// Cratis.CritterStack.Screenplay v0.30.0 pinned Marten 9.62.0 and WolverineFx 6.64.2, so it does not carry the v0.33.2 fixture pins.
    /// </summary>
    void Because() => _result = ScreenplayCompatibility.Evaluate(
        new a_provider(ScreenplayProviders.CritterStack, "0.30.0"),
        LoadedWith(
            new ResolvedScreenplayPackage("Marten", "10.1.0"),
            new ResolvedScreenplayPackage("WolverineFx", "7.1.1"),
            new ResolvedScreenplayPackage("WolverineFx.Marten", "7.1.1")));

    [Fact] void should_admit_generation() => _result.BlockingDiagnostic.ShouldBeNull();
    [Fact] void should_not_claim_canonical_support() => _result.Provenance.Compatibility.SupportTier.ShouldEqual(ScreenplaySupportTier.SourceReviewed);
    [Fact] void should_explain_the_required_provider_baseline() => _result.Provenance.Compatibility.Explanation.ShouldContain("provider 0.31.0 or newer");
}
