// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_RenderCommand.when_checking;

[Collection(CliSpecsCollection.Name)]
public class with_a_scaffold_refusal_hint_in_json : given.a_check_command
{
    const string Guidance = "Use --keep-scaffold-edits.";
    (int ExitCode, string Stdout, string Stderr) _output;

    void Establish()
    {
        _publication.Check(Arg.Any<ArtifactPublicationRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ArtifactPublicationCheckResult(0, 0, 0, 1, false, new([new("Program.cs", "refused", "a", "b", "edited")], null)) { Guidance = Guidance });
        _command = new RenderCommand(_planning, _publication);
        _settings.Output = OutputFormats.JsonCompact;
    }

    async Task Because() => _output = await Capture();

    [Fact] void should_still_refuse() => _output.ExitCode.ShouldEqual(ExitCodes.ValidationError);
    [Fact] void should_leave_the_hint_out() => _output.Stdout.Contains("hint", StringComparison.Ordinal).ShouldBeFalse();
}
