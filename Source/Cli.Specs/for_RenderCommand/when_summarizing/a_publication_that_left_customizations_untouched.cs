// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_RenderCommand.when_summarizing;

[Collection(CliSpecsCollection.Name)]
public class a_publication_that_left_customizations_untouched : given.a_check_command
{
    void Establish()
    {
        _settings.Check = false;
        _settings.Output = OutputFormats.Plain;
        _publication.Publish(Arg.Any<ArtifactPublicationRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ArtifactPublicationResult(1, 0, 0, new([new("New.cs", "write", null, "aaaaaaaaaaaaaaaaaaaa")], new("c1", "c2")) { Untouched = ["Customizations/"] }, false));
        _command = new RenderCommand(_planning, _publication);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_report_the_untouched_location(bool summary)
    {
        _settings.Summary = summary;

        var output = await Capture();

        output.ExitCode.ShouldEqual(ExitCodes.Success);
        output.Stdout.ShouldContain("untouched: Customizations/");
    }
}
