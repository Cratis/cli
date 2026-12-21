// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Workspaces;
using Fixture = Cratis.Cli.for_ScreenplayPlanning.when_carrying_semantic_exclusions.given.an_excluded_slice;

namespace Cratis.Cli.for_RenderCommand.when_rendering;

public class with_exclusions_in_a_persisted_identity_catalog : for_ScreenplayReleaseBaseline.given.a_release_model
{
    string _destination = null!;

    protected override string ModelSource => Fixture.HealthySource +
        "    slice StateView Review\n      event Reviewed\n      readmodel ReviewView\n        reviewId String\n      query AllReviews => ReviewView[]\n";

    void Establish()
    {
        _destination = Path.Combine(_root, "rendered");
        var opened = ScreenplayModelRoot.OpenForReleaseBaselineCheck(_root);
        opened.Success.ShouldBeTrue();
        var compilation = opened.Workspace.Compilation;
        Assert.True(compilation.Success, string.Join(Environment.NewLine, compilation.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}")));
        var slice = compilation.Value.Model.Application.Modules.Single().Features.Single().Slices.Single(slice => slice.Name == "Review");
        var state = PersistedIdentityStateSerializer.Deserialize(File.ReadAllBytes(Path.Combine(_root, ".screenplay", "identities.json")));
        state.IdentityCatalog.Semantics.ShouldContain(assignment => assignment.Id == slice.Id);

        File.WriteAllText(_document, ModelSource + "        scoped to identity\n");
    }

    async Task Because() => await Run("render", _root, "--name", "Model", "--destination", _destination);

    [Fact] void should_publish_the_admissible_model() => Assert.True(_exitCode == ExitCodes.Success, _error);
    [Fact] void should_report_the_exclusion() => (_output + _error).ShouldContain("CLI-RENDER-037");

    [Fact]
    void should_list_the_excluded_slice_in_the_published_report()
    {
        var report = File.ReadAllText(Path.Combine(_destination, "UNSUPPORTED.md"));
        report.ShouldContain("Projects/Registration/Review");
        report.ShouldContain("PLAY0268");
    }
}
