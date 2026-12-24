// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
public class and_origin_contracts_are_refused_with_a_pending_publication : given.an_origin_contracts_render
{
    const string Refused = $"{Project}=Shipping/refused.json";
    readonly List<(int ExitCode, string Output)> _results = [];
    string[] _before = null!;
    string[] _after = null!;

    void Establish()
    {
        Write("Shipping/refused.json", "{}");
        Write("out/.cratis-render/journal.json", "{}");
        Write("out/.cratis-render/backup/Program.cs", "// before");
        _settings.OriginContracts = [Refused];
        _before = Snapshot(_destination);
    }

    async Task Because()
    {
        foreach (var (check, keepScaffoldEdits) in new[] { (false, false), (true, false), (false, true) })
        {
            _settings.Check = check;
            _settings.KeepScaffoldEdits = keepScaffoldEdits;
            var (exitCode, stdout, stderr) = await Capture();
            _results.Add((exitCode, stdout + stderr));
        }

        _after = Snapshot(_destination);
    }

    [Fact] void should_report_a_validation_error_in_every_mode() => _results.TrueForAll(result => result.ExitCode == ExitCodes.ValidationError).ShouldBeTrue();
    [Fact] void should_report_the_option_in_every_mode() => _results.TrueForAll(result => result.Output.Contains(Refused, StringComparison.Ordinal)).ShouldBeTrue();
    [Fact] void should_not_recover() => _publication.DidNotReceive().Recover(Arg.Any<string>(), Arg.Any<CancellationToken>());
    [Fact] void should_not_plan() => _planning.DidNotReceive().Plan(Arg.Any<ScreenplayRenderRequest>(), Arg.Any<CancellationToken>());
    [Fact] void should_not_publish() => _publication.DidNotReceive().Publish(Arg.Any<ArtifactPublicationRequest>(), Arg.Any<CancellationToken>());
    [Fact] void should_leave_the_pending_publication_untouched() => _after.ShouldEqual(_before);
}
