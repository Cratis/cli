// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
public class and_origin_contracts_are_left_out_of_a_later_render : given.a_rendered_origin
{
    const string Code = "CLI-RENDER-042";
    (int ExitCode, string Stdout, string Stderr) _scopedCheck;
    (int ExitCode, string Stdout, string Stderr) _check;
    (int ExitCode, string Stdout, string Stderr) _render;
    (int ExitCode, string Stdout, string Stderr) _again;

    async Task Establish()
    {
        _settings.Destination = "Contracts";
        _settings.OriginContracts = [$"{Contracts}.csproj={Contracts}.json"];
        (await Capture()).ExitCode.ShouldEqual(ExitCodes.Success);
        _settings.OriginContracts = [];
    }

    async Task Because()
    {
        _settings.Check = true;
        _settings.Scope = ["Integration.Translation.TrackShipments"];
        _scopedCheck = await Capture();
        _settings.Scope = [];
        _check = await Capture();
        _settings.Check = false;
        _render = await Capture();
        _again = await Capture();
    }

    [Fact] void should_warn_when_checking_a_scope() => _scopedCheck.Stderr.ShouldContain(Code);
    [Fact] void should_warn_when_checking() => _check.Stderr.ShouldContain(Code);
    [Fact] void should_still_report_pending_changes_when_checking() => _check.ExitCode.ShouldEqual(ExitCodes.ChangesPending);
    [Fact] void should_warn_when_rendering() => _render.Stderr.ShouldContain(Code);
    [Fact] void should_name_the_contracts_project() => _render.Stderr.ShouldContain($"../{Contracts}.csproj");
    [Fact] void should_still_render() => _render.ExitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_not_warn_once_the_local_copies_are_back() => (_again.ExitCode, _again.Stderr.Contains(Code, StringComparison.Ordinal)).ShouldEqual((ExitCodes.Success, false));
}
