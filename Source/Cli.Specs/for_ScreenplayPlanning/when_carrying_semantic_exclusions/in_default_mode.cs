// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Stage.Contracts.Rendering;

namespace Cratis.Cli.for_ScreenplayPlanning.when_carrying_semantic_exclusions;

public class in_default_mode : given.an_excluded_slice
{
    ScreenplayRenderPlan _result = null!;

    void Because() => _result = _planning.PlanDocuments(new(_documents, "Projects", "cratis"), CancellationToken.None);

    [Fact] void should_plan_the_surviving_model() => _result.Success.ShouldBeTrue();
    [Fact] void should_warn_once_for_the_excluded_slice_with_a_remedy()
    {
        var warning = _result.Diagnostics.Single(diagnostic => diagnostic.Code == "CLI-RENDER-037");
        warning.Severity.ShouldEqual(ScreenplayDiagnosticSeverity.Warning);
        warning.Message.ShouldContain("Projects/Registration/Removed");
        warning.Message.ShouldContain("PLAY0268");
        warning.Message.ShouldContain("Remedy");
    }

    [Fact] void should_summarize_the_excluded_slices() => _result.Diagnostics.Single(diagnostic => diagnostic.Code == "CLI-RENDER-038").Message.ShouldContain("Excluded 1 of 2 slices");
    [Fact] void should_not_repeat_the_renderers_own_warning() => _result.Diagnostics.Any(diagnostic => diagnostic.Code == ArtifactRenderDegradationCodes.UnsupportedConstruct && diagnostic.Message.Contains("Projects/Registration/Removed", StringComparison.Ordinal)).ShouldBeFalse();
    [Fact] void should_keep_the_renderers_degradation_evidence() => _result.Artifacts!.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ArtifactRenderDegradationCodes.UnsupportedConstruct);
}
