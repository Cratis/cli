// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;
using Cratis.Screenplay.CanonicalCorpus;

#pragma warning disable MA0136 // The Screenplay compiler accepts either line ending in model source.

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
public class with_origin_contracts : given.a_check_command
{
    const string Contracts = "Shipping/Shipping.Events.Contracts/Shipping.Events.Contracts";
    const string OriginSource = """
        concept ShipmentOrderId : Uuid
        module Shipping
          feature Dispatch
            slice StateChange Fulfill
              event OrderFulfilled
                orderId ShipmentOrderId
              command FulfillOrder
                shipmentId Uuid identifier
                orderId ShipmentOrderId
                produces OrderFulfilled
                  for shipmentId
                  orderId = orderId
            slice Translate Publish
              direction outbound
              public event ShipmentDispatched
                orderId ShipmentOrderId
              projection ShipmentPublisher => ShipmentDispatched
                from OrderFulfilled
                  orderId = orderId
        """;
    (int ExitCode, string Stdout, string Stderr) _origin;
    (int ExitCode, string Stdout, string Stderr) _local;
    (int ExitCode, string Stdout, string Stderr) _consumer;
    (int ExitCode, string Stdout, string Stderr) _keepingEdits;
    (int ExitCode, string Stdout, string Stderr) _scoped;
    (int ExitCode, string Stdout, string Stderr) _freshScoped;
    string _project = null!;

    async Task Establish()
    {
        _command = new RenderCommand(new ScreenplayPlanning(), new ArtifactPublisher());
        _settings.Check = false;
        Directory.CreateDirectory(Path.Combine(_folder, "plays"));
        await File.WriteAllTextAsync(Path.Combine(_folder, "plays", "Shipping.play"), OriginSource);
        await File.WriteAllBytesAsync(Path.Combine(_folder, "plays", "PublicEvents.play"), [.. PublicEventsCorpus.V9.SourceForms.Single().Documents.Single().Bytes]);

        _settings.Path = "plays/Shipping.play";
        _settings.Name = "shipping";
        _settings.ProjectName = "Shipping";
        _settings.RootNamespace = "Shipping";
        _settings.Destination = "Shipping";
        _origin = await Capture();

        _settings.Path = "plays/PublicEvents.play";
        _settings.Name = "Contracts";
        _settings.ProjectName = null;
        _settings.RootNamespace = null;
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

    bool DeclaresTheEvent(string destination) => Directory.EnumerateFiles(Path.Combine(_folder, destination), "*.cs", SearchOption.AllDirectories)
        .Any(file => File.ReadAllText(file).Contains("record ShipmentDispatched", StringComparison.Ordinal));
}
