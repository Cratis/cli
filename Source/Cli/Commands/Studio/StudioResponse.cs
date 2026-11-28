// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Reads one bounded, correlated RPC result without forwarding remote diagnostics.</summary>
internal static class StudioResponse
{
    internal static async Task<JsonNode> Read(HttpContent content, long id, int limit, CancellationToken cancellationToken)
    {
        await content.LoadIntoBufferAsync(limit, cancellationToken);
        var body = await content.ReadAsStringAsync(cancellationToken);
        foreach (var text in content.Headers.ContentType?.MediaType == "text/event-stream" ? Events(body) : [body])
        {
            if (JsonNode.Parse(text) is not JsonObject message || !Matches(message["id"], id)) continue;
            if (!Success(message)) break;
            if (message["result"] is JsonObject result) return result;
        }
        throw new StudioMcpError("Studio returned no matching successful MCP response.");
    }

    internal static bool Contains(JsonNode? node, string bearer) => node switch
    {
        JsonValue value when value.TryGetValue<string>(out var text) => text.Contains(bearer, StringComparison.Ordinal),
        JsonArray array => array.Any(item => Contains(item, bearer)),
        JsonObject obj => obj.Any(pair => pair.Key.Contains(bearer, StringComparison.Ordinal) || Contains(pair.Value, bearer)),
        _ => false
    };

    static bool Matches(JsonNode? node, long id) => node is JsonValue value && value.TryGetValue<long>(out var number) && number == id;

    static bool Success(JsonObject message) => message["jsonrpc"]?.ToString() == "2.0" && !message.ContainsKey("method") && !message.ContainsKey("error");

    static IEnumerable<string> Events(string body) => body.Replace("\r\n", "\n", StringComparison.Ordinal).Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
        .Select(data => string.Join('\n', data.Split('\n').Where(line => line.StartsWith("data:", StringComparison.Ordinal)).Select(line => line[5..].TrimStart())))
        .Where(text => text.Length != 0);
}
