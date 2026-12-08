// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ScreenplayPlanning.when_carrying_semantic_exclusions;

public class with_a_scope_naming_a_feature_that_shares_an_excluded_slice_address : given.an_excluded_slice
{
    const string Nested = "    feature Removed\n      slice StateChange Child\n        command Child\n          projectId Uuid identifier\n          produces ChildDone\n            for projectId\n        event ChildDone\n";

    ScreenplayRenderPlan _result = null!;

    void Because() => _result = _planning.PlanDocuments(new(Documents(Source + Nested), "Projects", "cratis") { Scope = ["Projects.Registration.Removed.Child"] }, CancellationToken.None);

    [Fact] void should_resolve_the_scope_to_the_healthy_slice() => _result.Success.ShouldBeTrue();
    [Fact] void should_not_report_the_scope_as_excluded() => _result.Diagnostics.Any(diagnostic => diagnostic.Code == "CLI-RENDER-039").ShouldBeFalse();
}
