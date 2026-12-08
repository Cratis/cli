// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_RenderCommand.when_summarizing;

[Collection(CliSpecsCollection.Name)]
public class a_publication_with_a_kept_scaffold_file : given.a_check_command
{
    void Establish()
    {
        _settings.Check = false;
        _settings.Output = OutputFormats.Plain;
        _settings.Summary = true;
        _publication.Publish(Arg.Any<ArtifactPublicationRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ArtifactPublicationResult(
                1,
                0,
                0,
                new([new("New.cs", "write", null, "aaaaaaaaaaaaaaaaaaaa")], new("c1", "c2"))
                {
                    Kept = [new("Program.cs", "kept", "b1", "b2", "edited and kept")]
                },
                false));
        _command = new RenderCommand(_planning, _publication);
    }

    [Fact]
    public async Task should_note_the_kept_file_with_its_reason()
    {
        var output = await Capture();

        output.Stdout.ShouldContain("kept: Program.cs — edited and kept");
    }
}
