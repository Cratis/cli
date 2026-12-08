// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
public class and_a_scaffold_refusal_has_guidance : given.a_check_command
{
    const string Guidance = "Use --keep-scaffold-edits or --scope Library.";
    (int ExitCode, string Stdout, string Stderr) _output;

    void Establish()
    {
        _settings.Check = false;
        _publication.Publish(Arg.Any<ArtifactPublicationRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ArtifactPublicationResult>(new UnsafeArtifactPublication("Managed artifact 'Program.cs' was modified by the user; pass --force to replace it.", null, Guidance)));
        _command = new RenderCommand(_planning, _publication);
    }

    async Task Because() => _output = await Capture();

    [Fact] void should_keep_the_validation_exit_code() => _output.ExitCode.ShouldEqual(ExitCodes.ValidationError);
    [Fact] void should_report_the_guidance_as_the_suggestion() => _output.Stderr.ShouldContain(Guidance);
}
