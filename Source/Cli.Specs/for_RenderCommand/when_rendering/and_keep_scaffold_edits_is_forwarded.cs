// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
public class and_keep_scaffold_edits_is_forwarded : given.a_render_command
{
    int _result;

    void Establish() => _settings.KeepScaffoldEdits = true;

    async Task Because() => _result = await Execute();

    [Fact] void should_succeed() => _result.ShouldEqual(ExitCodes.Success);
    [Fact]
    void should_forward_the_option_to_publication() =>
        _publication.Received(1).Publish(Arg.Is<ArtifactPublicationRequest>(_ => _.KeepScaffoldEdits && !_.Force), Arg.Any<CancellationToken>());
}
