// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
public class with_origin_contracts : given.a_rendered_origin
{
    (int ExitCode, string Stdout, string Stderr) _local;
    (int ExitCode, string Stdout, string Stderr) _consumer;
    (int ExitCode, string Stdout, string Stderr) _keepingEdits;
    (int ExitCode, string Stdout, string Stderr) _scoped;
    (int ExitCode, string Stdout, string Stderr) _freshScoped;
    string _project = null!;

    async Task Establish()
    {
        _settings.Destination = "Local";
        _local = await Capture();
    }

    async Task Because()
    {
        _settings.OriginContracts = [$"{Contracts}.csproj={Contracts}.json"];
        _settings.Destination = "Contracts";
        _consumer = await Capture();
        var project = Path.Combine(_folder, "Contracts", "Contracts.csproj");
        _project = await File.ReadAllTextAsync(project);

        await File.AppendAllTextAsync(project, "<!-- edited -->\n");
        _settings.KeepScaffoldEdits = true;
        _keepingEdits = await Capture();
        _settings.KeepScaffoldEdits = false;

        _settings.Scope = ["Integration.Translation.TrackShipments"];
        _scoped = await Capture();
        _settings.Destination = "Fresh";
        _freshScoped = await Capture();
    }

    [Fact] void should_render_the_origin() => _origin.ExitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_render_the_consumer() => _consumer.ExitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_reference_the_origin_project() => _project.ShouldContain($"ProjectReference Include=\"../{Contracts}.csproj\"");
    [Fact] void should_not_declare_the_event_of_the_origin() => DeclaresTheEvent("Contracts").ShouldBeFalse();
    [Fact] void should_still_declare_the_event_without_the_option() => (_local.ExitCode, DeclaresTheEvent("Local")).ShouldEqual((ExitCodes.Success, true));
    [Fact] void should_keep_an_edited_project_file() => (_keepingEdits.ExitCode, File.ReadAllText(Path.Combine(_folder, "Contracts", "Contracts.csproj")).EndsWith("<!-- edited -->\n", StringComparison.Ordinal)).ShouldEqual((ExitCodes.Success, true));
    [Fact] void should_render_a_scope_into_the_existing_consumer() => _scoped.ExitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_not_warn_when_the_project_exists() => _scoped.Stderr.Contains("CLI-RENDER-041", StringComparison.Ordinal).ShouldBeFalse();
    [Fact] void should_warn_when_a_scope_creates_the_project() => _freshScoped.Stderr.ShouldContain("CLI-RENDER-041");
    [Fact] void should_not_report_the_origin_as_left_out() => (_consumer.Stderr + _keepingEdits.Stderr + _scoped.Stderr).Contains("CLI-RENDER-042", StringComparison.Ordinal).ShouldBeFalse();

    bool DeclaresTheEvent(string destination) => Directory.EnumerateFiles(Path.Combine(_folder, destination), "*.cs", SearchOption.AllDirectories)
        .Any(file => File.ReadAllText(file).Contains("record ShipmentDispatched", StringComparison.Ordinal));
}
