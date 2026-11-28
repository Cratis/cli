// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Translates downstream ids to host-owned ids, and releases only successful results.</summary>
/// <param name="client">The host-owned client.</param>
/// <param name="admission">The active prompt admission gate.</param>
internal sealed class StudioAgentRpc(StudioMcpClient client, StudioAgentAdmission admission)
{
    internal async Task<JsonObject?> Dispatch(JsonObject message, CancellationToken cancellationToken)
    {
        if (message["method"]?.ToString() == "notifications/cancelled")
        {
            await client.NotifyCancellation(message, cancellationToken);
            return null;
        }
        var permit = admission.Admit(message);
        JsonObject response = new() { ["jsonrpc"] = "2.0", ["id"] = message["id"]?.DeepClone() };
        try
        {
            if (!permit()) throw new StudioMcpError("Not admitted");
            response["result"] = await client.Forward(message, permit, cancellationToken);
        }
        catch (StudioSignInRequired refused)
        {
            response["error"] = Error(-32001, refused.Message);
        }
        catch (Exception)
        {
            response["error"] = Error(-32000, "Studio tool unavailable or not permitted for this prompt.");
        }
        return message["id"] is null ? null : response;
    }

    static JsonObject Error(int code, string message) => new() { ["code"] = code, ["message"] = message };
}
