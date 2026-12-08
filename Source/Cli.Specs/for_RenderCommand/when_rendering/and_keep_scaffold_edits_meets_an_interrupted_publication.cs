// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
public class and_keep_scaffold_edits_meets_an_interrupted_publication : given.a_render_command
{
    int _result;

    void Establish()
    {
        _settings.KeepScaffoldEdits = true;
        _settings.Path = "MyApp.play";
        _settings.Destination = "out";
        Directory.CreateDirectory(Path.Combine(_folder, "out", ".cratis-render"));
    }

    async Task Because() => _result = await Execute();

    [Fact] void should_report_a_validation_error() => _result.ShouldEqual(ExitCodes.ValidationError);
    [Fact] void should_not_recover() => _publication.DidNotReceive().Recover(Arg.Any<string>(), Arg.Any<CancellationToken>());
    [Fact] void should_not_publish() => _publication.DidNotReceive().Publish(Arg.Any<ArtifactPublicationRequest>(), Arg.Any<CancellationToken>());
}
