// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;
using Cratis.Screenplay.CanonicalCorpus;

#pragma warning disable MA0136 // The Screenplay compiler accepts either line ending in model source.

namespace Cratis.Cli.for_RenderCommand.given;

/// <summary>
/// Renders an origin with a public event, and leaves the settings ready to render the application consuming it.
/// </summary>
public class a_rendered_origin : a_check_command
{
    protected const string Contracts = "Shipping/Shipping.Events.Contracts/Shipping.Events.Contracts";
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
    protected (int ExitCode, string Stdout, string Stderr) _origin;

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
    }
}
