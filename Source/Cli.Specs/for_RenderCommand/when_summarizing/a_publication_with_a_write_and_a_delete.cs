// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_RenderCommand.when_summarizing;

[Collection(CliSpecsCollection.Name)]
public class a_publication_with_a_write_and_a_delete : given.a_check_command
{
    void Establish()
    {
        _settings.Check = false;
        _settings.Output = OutputFormats.Plain;
        _settings.Summary = true;
        _publication.Publish(Arg.Any<ArtifactPublicationRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ArtifactPublicationResult(
                3,
                1,
                2,
                new(
                    [new("New.cs", "write", null, "aaaaaaaaaaaaaaaaaaaa"), new("Old.cs", "delete", "bbbbbbbbbbbbbbbbbbbb", null)],
                    new("c1", "c2")),
                false));
        _command = new RenderCommand(_planning, _publication);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_list_the_writes_and_deletes_in_receipt_order(bool verbose)
    {
        _settings.Verbose = verbose;

        var output = await Capture();

        output.ExitCode.ShouldEqual(ExitCodes.Success);
        output.Stdout.ShouldContain("3 written, 1 removed, 2 unchanged");
        output.Stdout.IndexOf("write: New.cs", StringComparison.Ordinal).ShouldBeLessThan(output.Stdout.IndexOf("delete: Old.cs", StringComparison.Ordinal));
        output.Stdout.Contains("bbbbbbbbbbbb").ShouldEqual(verbose);
    }
}
