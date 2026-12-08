// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ScreenplayPlanning.when_carrying_semantic_exclusions;

public class with_a_scope_naming_an_excluded_slice : given.an_excluded_slice
{
    ScreenplayRenderPlan _result = null!;

    void Because() => _result = _planning.PlanDocuments(new(_documents, "Projects", "cratis") { Scope = ["Projects.Registration.Removed"] }, CancellationToken.None);

    [Fact] void should_refuse_the_render() => _result.Success.ShouldBeFalse();
    [Fact] void should_name_the_excluded_slice() => _result.Diagnostics.Single(diagnostic => diagnostic.Code == "CLI-RENDER-039").Message.ShouldContain("Projects/Registration/Removed");
    [Fact] void should_not_report_an_unknown_scope() => _result.Diagnostics.Any(diagnostic => diagnostic.Code == "CLI-RENDER-011").ShouldBeFalse();
    [Fact] void should_not_invoke_the_renderer() => _requests.ShouldBeEmpty();
}
