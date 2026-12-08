// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ScreenplayPlanning.when_carrying_semantic_exclusions;

public class in_strict_mode : given.an_excluded_slice
{
    ScreenplayRenderPlan _result = null!;

    void Because() => _result = _planning.PlanDocuments(new(_documents, "Projects", "cratis") { Strict = true }, CancellationToken.None);

    [Fact] void should_refuse_the_render() => _result.Success.ShouldBeFalse();
    [Fact] void should_plan_nothing() => _result.Artifacts.ShouldBeNull();
    [Fact] void should_not_invoke_the_renderer() => _requests.ShouldBeEmpty();
    [Fact] void should_report_the_original_binding_error() => _result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == "PLAY0268" && diagnostic.Severity == ScreenplayDiagnosticSeverity.Error);
    [Fact] void should_not_report_exclusions() => _result.Diagnostics.Any(diagnostic => diagnostic.Code == "CLI-RENDER-037").ShouldBeFalse();
}
