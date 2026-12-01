// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;
using Cratis.Screenplay.Semantics;
using Cratis.Stage.Contracts.Rendering;

namespace Cratis.Cli.for_ArtifactPublisher;

public class when_publishing_folders_that_differ_only_in_case : given.an_artifact_publication
{
    async Task Establish()
    {
        var planner = Substitute.For<IArtifactRenderPlanner>();
        planner.Plan(Arg.Any<ArtifactRenderRequest>()).Returns(call => ArtifactRenderPlan.Create(
            call.Arg<ArtifactRenderRequest>(),
            [
                PlannedArtifact.CreateText("A/x.cs", "class X;\n"),
                PlannedArtifact.CreateText("a/y.cs", "class Y;\n")
            ],
            [],
            [],
            [],
            []));
        _planning = new(new SemanticModelCompiler(), new RenderTargetRoster([new CratisRenderTarget(planner)]));
        _plan = (await Plan()).Artifacts;
    }

    async Task Because() => await Publish();

    [Fact] void should_publish_both_artifacts() => _plan.Artifacts.All(_ => File.Exists(ArtifactPath(_.RelativePath))).ShouldBeTrue();
    [Fact] void should_publish_the_manifest() => File.Exists(ArtifactPublicationStorage.ManifestPath(_destination)).ShouldBeTrue();
    [Fact] void should_leave_nothing_in_the_control_directory() => Directory.Exists(ArtifactPublicationStorage.ControlPath(_destination)).ShouldBeFalse();
}
