// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Build.for_McpHttpBridge.given;

public class a_bridged_server : Specification
{
    /// <summary>A stand-in MCP server: it logs a line of its own, then answers every request with its id and method, and ignores notifications.</summary>
    static readonly string Server = string.Join('\n', [
        "echo '{\"jsonrpc\":\"2.0\",\"method\":\"notifications/message\",\"params\":{}}'",
        "count=0; suffix=",
        "while IFS= read -r line; do",
        "  count=$((count+1)); if [ \"$1\" = count ]; then suffix=',\"received\":'$count; fi",
        "  case \"$line\" in",
        "    *'\"id\":'*) id=$(printf '%s' \"$line\" | sed 's/.*\"id\":\\([^,}]*\\).*/\\1/'); method=$(printf '%s' \"$line\" | sed 's/.*\"method\":\"\\([^\"]*\\)\".*/\\1/'); printf '{\"jsonrpc\":\"2.0\",\"id\":%s,\"result\":{\"method\":\"%s\"%s}}\\n' \"$id\" \"$method\" \"$suffix\";;",
        "  esac",
        "done"
    ]);

    protected const string ListRequest = """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""";

    protected McpHttpBridge _bridge;
    protected BuildAgentTool _described;
    protected HttpClient _client;

    void Establish()
    {
        _bridge = McpHttpBridge.Start("/bin/sh", ["-c", Server], Path.GetTempPath());
        _described = Describe(_bridge);
        _client = new HttpClient();
    }

    async Task Destroy()
    {
        _client.Dispose();
        await _bridge.DisposeAsync();
    }

    internal static McpHttpBridge Start(BridgeRequestBodies bodies) =>
        McpHttpBridge.Start("/bin/sh", ["-c", Server, "bridge-fixture", "count"], Path.GetTempPath(), bodies);

    internal static BuildAgentTool Describe(McpHttpBridge bridge) =>
        bridge.Describe(new BuildAgentTool("screenplay", "/bin/sh", ["-c", Server], null, null, ["read"]));

    /// <summary>Starts a bridge over a stand-in server that behaves as the given shell script says.</summary>
    /// <param name="script">The script the server runs.</param>
    /// <param name="bodies">The budgets, with short deadlines where a spec waits on them.</param>
    /// <returns>The bridge.</returns>
    internal static McpHttpBridge StartScripted(string script, BridgeRequestBodies bodies) =>
        McpHttpBridge.Start("/bin/sh", ["-c", script], Path.GetTempPath(), bodies);

    protected Task<HttpResponseMessage> Post(string body, string? token) => Post(_described, body, token);

    protected Task<HttpResponseMessage> Post(BuildAgentTool tool, string body, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, tool.Url) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };
        if (token is not null) request.Headers.Add("Authorization", $"Bearer {token}");
        return _client.SendAsync(request);
    }

    /// <summary>Gets a bound on a wait, so a hang fails the spec instead of stalling the run.</summary>
    /// <param name="task">What is awaited.</param>
    /// <typeparam name="T">Its result.</typeparam>
    /// <returns>The result.</returns>
    protected static Task<T> Promptly<T>(Task<T> task) => task.WaitAsync(TimeSpan.FromSeconds(20));
}
