// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Mcp;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Workspaces;
using Cratis.Stage.Contracts.Rendering;
using Cratis.Stage.Contracts.Semantics;
using Cratis.Stage.Rendering.Cratis;

namespace Cratis.Cli.for_ScreenplayPlanning.when_carrying_semantic_exclusions;

public class with_a_release_baseline : for_ScreenplayReleaseBaseline.given.a_release_model
{
    const string ReviewQuery = "      query AllReviews => ReviewView[]";
    const string RecordCommand = "      command Record\n        recordId Uuid identifier\n        value String\n        produces Recorded\n          for recordId\n          value = value\n";
    readonly List<ArtifactRenderRequest> _requests = [];
    ScreenplayPlanning _planning = null!;
    ScreenplayRenderPlan _result = null!;

    protected override string ModelSource => Source.Replace("      event Recorded", RecordCommand + "      event Recorded", StringComparison.Ordinal) +
        "    slice StateView Review\n      event Reviewed\n      readmodel ReviewView\n        reviewId String\n" + ReviewQuery + '\n';

    void Establish()
    {
        var compiler = new SemanticModelCompiler();
        var planner = Substitute.For<IArtifactRenderPlanner>();
        planner.Plan(Arg.Any<ArtifactRenderRequest>()).Returns(call =>
        {
            var request = call.Arg<ArtifactRenderRequest>();
            _requests.Add(request);
            return new CratisArtifactRenderPlanner().Plan(request);
        });
        _planning = new(compiler, new RenderTargetRoster([new CratisRenderTarget(planner)]));

        ReleaseBaselineCommands.Admit(_root, "v1.0").ExitCode.ShouldEqual(0);
        var source = ModelSource.Replace("value String", "value Int", StringComparison.Ordinal)
            .Replace(ReviewQuery, ReviewQuery + "\n        scoped to identity", StringComparison.Ordinal);
        File.WriteAllText(_document, source);

        var opened = ScreenplayModelRoot.OpenForReleaseBaselineCheck(_root);
        opened.Success.ShouldBeTrue();
        var workspace = opened.Workspace;
        var documents = workspace.Documents.Select(document => SemanticSourceDocument.Create(document.Id, document.StableKey, document.Path.Value, document.Text));
        var admissible = compiler.CompileAdmissible(workspace.ApplicationName, SemanticDocumentSet.Create([.. documents], workspace.IdentityCatalog, workspace.AttachmentContents));
        admissible.Compilation.Success.ShouldBeTrue();
        admissible.Exclusions.ShouldContain(exclusion => exclusion.Kind == SemanticExclusionKind.Slice &&
            exclusion.Address == "M/F/Review" && exclusion.Diagnostics.Any(diagnostic => diagnostic.Code == "PLAY0268"));
    }

    async Task Because() => _result = await _planning.Plan(new(_root, "Model", "cratis"), CancellationToken.None);

    [Fact] void should_plan_the_admissible_model() => Assert.True(_result.Success, string.Join(Environment.NewLine, _result.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}")));
    [Fact] void should_report_the_exclusion() => _result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == "CLI-RENDER-037");
    [Fact] void should_check_the_admitted_revisions() => _requests.Single().ReleaseBaseline.Status.ShouldEqual(ReleaseBaselineAssessmentStatus.Checked);
    [Fact] void should_not_report_the_baseline_as_unavailable() => _result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldNotContain("STAGE-BASELINE-004");
    [Fact] void should_report_the_changed_rendered_event() => _result.Diagnostics.ShouldContain(diagnostic =>
        diagnostic.Code == "STAGE-BASELINE-001" && diagnostic.Message.Contains("Recorded", StringComparison.Ordinal));
    [Fact] void should_not_treat_the_excluded_event_as_removed() => _result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldNotContain("STAGE-BASELINE-002");
}
