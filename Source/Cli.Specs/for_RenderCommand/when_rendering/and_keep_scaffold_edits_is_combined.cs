// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
public class and_keep_scaffold_edits_is_combined : given.a_render_command
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task should_be_a_validation_error_before_planning(bool force, bool upgradeProfile)
    {
        _settings.KeepScaffoldEdits = true;
        _settings.Force = force;
        _settings.UpgradeProfile = upgradeProfile;

        var result = await Execute();

        result.ShouldEqual(ExitCodes.ValidationError);
        await _planning.DidNotReceive().Plan(Arg.Any<ScreenplayRenderRequest>(), Arg.Any<CancellationToken>());
        await _publication.DidNotReceive().Publish(Arg.Any<ArtifactPublicationRequest>(), Arg.Any<CancellationToken>());
    }
}
