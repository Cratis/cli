// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace Cratis.Cli.Commands.Studio;

/// <summary>
/// Calls Studio tools with a renewable, resource-bound bearer.
/// </summary>
/// <param name="http">http for the bound Studio connection.</param>
/// <param name="server">server for the bound Studio connection.</param>
/// <param name="access">access for the bound Studio connection.</param>
public sealed class StudioMcpClient(HttpClient http, Uri server, Func<string?, CancellationToken, Task<string>> access)
{
    const string ProtocolVersion = "2025-06-18";

    readonly ConcurrentDictionary<string, byte> _pending = new(StringComparer.Ordinal);
    string? _session;
    string? _version;
    long _nextId;

    internal int ResponseLimit { get; init; } = 16 * 1024 * 1024;
    internal TimeSpan Deadline { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Calls a tool and reads its structured answer.
    /// </summary>
    /// <param name="name">The tool's name.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>What the tool answered, as JSON when it answered JSON, else as a JSON string.</returns>
    /// <exception cref="StudioMcpError">The server or the tool answered with an error.</exception>
    public async Task<JsonNode?> Call(string name, JsonObject arguments, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Deadline);
        cancellationToken = deadline.Token;
        await Open(cancellationToken);
        var result = await Request("tools/call", new JsonObject { ["name"] = name, ["arguments"] = arguments }, cancellationToken);
        if (Failed(result)) throw new StudioMcpError($"The tool {name} failed.");
        if (result?["structuredContent"] is JsonNode structured) return structured.DeepClone();
        var text = string.Concat((result?["content"] as JsonArray ?? []).Select(Text));
        try
        {
            return JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            return JsonValue.Create(text);
        }
    }

    internal async Task<JsonNode?> Forward(JsonObject input, Func<bool> admitted, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Deadline);
        var message = new JsonObject { ["jsonrpc"] = "2.0", ["method"] = input["method"]?.DeepClone(), ["params"] = input["params"]?.DeepClone() };
        if (input["id"] is not { } id) return await Send(message, deadline.Token, admitted: admitted);
        message["id"] = Interlocked.Increment(ref _nextId);
        var key = id.ToJsonString();
        if (!_pending.TryAdd(key, 0)) throw new StudioMcpError("Duplicate MCP request id.");
        try
        {
            var result = await Send(message, deadline.Token, admitted: admitted);
            if (Failed(result)) throw new StudioMcpError("Studio tool failed.");
            return result;
        }
        finally
        {
            _pending.TryRemove(key, out _);
        }
    }

    static bool Failed(JsonNode? result) => result?["isError"]?.GetValueKind() == JsonValueKind.True;

    static string? Text(JsonNode? block) => block is JsonObject obj ? StringValue(obj["text"]) : null;

    static string? StringValue(JsonNode? field) => field?.GetValueKind() == JsonValueKind.String ? field.GetValue<string>() : null;

    async Task Open(CancellationToken cancellationToken)
    {
        if (_session is not null) return;
        var initialize = new JsonObject
        {
            ["protocolVersion"] = ProtocolVersion,
            ["capabilities"] = new JsonObject(),
            ["clientInfo"] = new JsonObject { ["name"] = "cratis-cli", ["version"] = typeof(StudioMcpClient).Assembly.GetName().Version?.ToString() ?? "0" }
        };
        await Request("initialize", initialize, cancellationToken);
        await Send(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "notifications/initialized" }, cancellationToken);
        _session ??= string.Empty;
    }

    async Task<JsonNode?> Request(string method, JsonObject parameters, CancellationToken cancellationToken)
    {
        var id = Interlocked.Increment(ref _nextId);
        return await Send(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = parameters }, cancellationToken);
    }

    async Task<JsonNode?> Send(JsonObject message, CancellationToken cancellationToken, string? rejected = null, Func<bool>? admitted = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(server, "/mcp"))
        {
            Content = new StringContent(message.ToJsonString(), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await access(rejected, cancellationToken));
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");
        var initialize = message["method"]?.ToString() == "initialize";
        if (!initialize) SetSessionHeaders(request);

        if (admitted?.Invoke() == false) throw new StudioMcpError("Studio prompt is no longer approved.");
        cancellationToken.ThrowIfCancellationRequested();
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.StatusCode != System.Net.HttpStatusCode.Unauthorized) return await Read(message, request, response, cancellationToken);
        if (rejected is not null) throw new StudioSignInRequired();
        return await Send(message, cancellationToken, request.Headers.Authorization.Parameter, admitted);
    }

    async Task<JsonNode?> Read(JsonObject message, HttpRequestMessage request, HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode) throw new StudioMcpError($"Studio's MCP server answered {(int)response.StatusCode}.");
        if (message["id"] is null) return null;

        var result = await new StudioResponse(ResponseLimit, request.Headers.Authorization!.Parameter!).Read(response.Content, message["id"]!.GetValue<long>(), cancellationToken);
        if (message["method"]?.ToString() == "initialize") AcceptSession(result, response);
        return result;
    }

    void AcceptSession(JsonNode result, HttpResponseMessage response)
    {
        var version = StringValue(result["protocolVersion"]);
        if (!DateOnly.TryParseExact(version, "yyyy-MM-dd", out _))
            throw new StudioMcpError("Studio returned an invalid MCP protocol version.");
        _version = version;
        _session = response.Headers.TryGetValues("Mcp-Session-Id", out var sessions) ? sessions.FirstOrDefault() : null;
    }

    void SetSessionHeaders(HttpRequestMessage request)
    {
        if (_version is not null) request.Headers.Add("MCP-Protocol-Version", _version);
        if (!string.IsNullOrEmpty(_session)) request.Headers.Add("Mcp-Session-Id", _session);
    }
}
