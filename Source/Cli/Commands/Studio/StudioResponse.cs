// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Reads one bounded, correlated RPC result without forwarding remote diagnostics.</summary>
internal static class StudioResponse
{
    internal static async Task<JsonNode> Read(HttpContent content, long id, int limit, CancellationToken cancellationToken)
    {
        try
        {
            if (content.Headers.ContentType?.MediaType == "text/event-stream")
            {
                using var stream = new StreamReader(await content.ReadAsStreamAsync(cancellationToken));
                var reader = new DirectMcpBoundedReader(stream, limit);
                await foreach (var text in DirectMcpServerSentEvents.Read(reader, cancellationToken))
                {
                    if (Result(text, id) is { } result) return result;
                }
            }
            else
            {
                await content.LoadIntoBufferAsync(limit, cancellationToken);
                return Result(await content.ReadAsStringAsync(cancellationToken), id) ?? throw Invalid();
            }
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or DirectMcpMessageTooLarge)
        {
            throw Invalid();
        }
        throw Invalid();
    }

    static StudioMcpError Invalid() => new("Studio returned no matching successful MCP response.");

    static JsonObject? Result(string text, long id)
    {
        if (JsonNode.Parse(text, documentOptions: new() { AllowDuplicateProperties = false }) is not JsonObject message || !Matches(message["id"], id)) return null;
        return Success(message) && message["result"] is JsonObject result ? result : throw Invalid();
    }

    static bool Matches(JsonNode? node, long id) => node is JsonValue value && value.TryGetValue<long>(out var number) && number == id;

    static bool Success(JsonObject message) => message["jsonrpc"]?.ToString() == "2.0" && !message.ContainsKey("method") && !message.ContainsKey("error");
}
