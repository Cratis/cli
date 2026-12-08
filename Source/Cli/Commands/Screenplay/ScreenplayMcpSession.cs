// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Text;

namespace Cratis.Cli.Commands.Screenplay;

internal sealed class ScreenplayMcpSession : IDisposable
{
    readonly BlockingCollection<string> _requests = [];
    readonly BlockingCollection<string> _responses = [];
    readonly Task _server;
    int _id;

    internal ScreenplayMcpSession(IScreenplayMcpRunner runner, string root)
    {
        _server = Task.Run(() => Serve(runner, root));
    }

    public void Dispose()
    {
        _requests.CompleteAdding();
        try
        {
            _server.GetAwaiter().GetResult();
        }
        finally
        {
            _requests.Dispose();
            _responses.Dispose();
        }
    }

    internal void Initialize()
    {
        _ = Request("initialize", new
        {
            protocolVersion = "2025-06-18",
            capabilities = new { },
            clientInfo = new { name = "cratis-cli", version = "1.0.0" }
        });
        _requests.Add("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}\n");
    }

    internal bool Advertises(string tool, string parameter)
    {
        string? cursor = null;
        do
        {
            var page = Request("tools/list", cursor is null ? new { } : new { cursor });
            if (page.TryGetProperty("tools", out var tools) && tools.ValueKind == JsonValueKind.Array)
            {
                foreach (var candidate in tools.EnumerateArray())
                {
                    if (candidate.TryGetProperty("name", out var name) && name.GetString() == tool)
                    {
                        return candidate.TryGetProperty("inputSchema", out var schema) &&
                            schema.TryGetProperty("properties", out var properties) &&
                            properties.ValueKind == JsonValueKind.Object &&
                            properties.TryGetProperty(parameter, out _);
                    }
                }
            }

            cursor = page.TryGetProperty("nextCursor", out var next) && next.ValueKind == JsonValueKind.String ? next.GetString() : null;
        }
        while (cursor is not null);
        return false;
    }

    internal JsonElement Call(string name, object arguments, bool allowAuthoringRefusal = false)
    {
        var result = Request("tools/call", new { name, arguments });
        var content = result.GetProperty("structuredContent");
        if (!result.GetProperty("isError").GetBoolean()) return content;
        if (!allowAuthoringRefusal || !IsAuthoringRefusal(content))
        {
            throw new ScreenplayModelReadRefused(content.GetRawText());
        }

        return content;
    }

    internal JsonElement CallForReport(string name, object arguments)
    {
        // The tool's refusal is itself the report to show, so the structured content is returned whether or not the
        // tool flagged it, and a protocol error is refused by its own message rather than its raw JSON-RPC envelope.
        var result = Request("tools/call", new { name, arguments }, refuseByProtocolErrorMessage: true);
        return result.GetProperty("structuredContent");
    }

    static bool IsAuthoringRefusal(JsonElement content) =>
        content.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.False &&
        content.TryGetProperty("conflicts", out var conflicts) && conflicts.ValueKind == JsonValueKind.Array &&
        content.TryGetProperty("failureKind", out var kind) && kind.ValueKind == JsonValueKind.String && kind.GetString() != "StaleRevision" &&
        !content.TryGetProperty("proposalId", out _);

    void Serve(IScreenplayMcpRunner runner, string root)
    {
        try
        {
            using var input = new RequestReader(_requests);
            using var output = new ResponseWriter(_responses);
            runner.Run(root, input, output);
        }
        finally
        {
            _responses.CompleteAdding();
        }
    }

    JsonElement Request(string method, object parameters, bool refuseByProtocolErrorMessage = false)
    {
        var id = ++_id;
        _requests.Add(JsonSerializer.Serialize(new { jsonrpc = "2.0", id, method, @params = parameters }) + "\n");
        if (!_responses.TryTake(out var response, Timeout.Infinite))
        {
            throw new ScreenplayModelReadRefused("The embedded Screenplay server closed before replying.");
        }

        using var json = JsonDocument.Parse(response, new() { MaxDepth = 256 });
        var reply = json.RootElement;
        if (reply.GetProperty("id").GetInt32() != id)
        {
            throw new ScreenplayModelReadRefused("The embedded Screenplay server returned an unexpected response ID.");
        }

        if (reply.TryGetProperty("error", out var error))
        {
            throw new ScreenplayModelReadRefused(
                refuseByProtocolErrorMessage && error.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String
                    ? message.GetString()!
                    : error.GetRawText(),
                error.TryGetProperty("data", out var data) && data.TryGetProperty("failureKind", out var kind) ? kind.GetString() : null);
        }

        return reply.GetProperty("result").Clone();
    }

    sealed class RequestReader(BlockingCollection<string> requests) : TextReader
    {
        string _line = string.Empty;
        int _index;

        public override int Read()
        {
            if (_index == _line.Length)
            {
                if (!requests.TryTake(out var line, Timeout.Infinite)) return -1;
                _line = line;
                _index = 0;
            }

            return _line[_index++];
        }
    }

    sealed class ResponseWriter(BlockingCollection<string> responses) : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;

        public override void WriteLine(string? value) => responses.Add(value ?? string.Empty);
    }
}
