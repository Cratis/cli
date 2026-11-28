// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Build;
using Cratis.Cli.Commands.Studio.given;

namespace Cratis.Cli.Commands.Studio.for_StudioAgentHost;

public class when_cancelling_an_acp_call
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_notify_the_original_session_and_release_only_the_matching_http_waiter(bool checkEndpoint)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var ct = timeout.Token;
        var endpoint = new Endpoint();
        using var upstream = new HttpClient(endpoint);
        var client = new StudioMcpClient(upstream, new Uri(an_oauth_server.Binding.Resource), (_, _) => Task.FromResult("test-access"));
        await using var pipe = new StudioAgentPipe(new StudioAgentRpc(client, new StudioAgentAdmission()).Dispatch);
        var binary = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "Cratis.Cli.exe" : "Cratis.Cli");
        await using var bridge = McpHttpBridge.Start(binary, ["studio", "_bridge", "--pipe", pipe.Id.ToString("N")], AppContext.BaseDirectory);
        var tool = bridge.Describe(Build.given.a_session.With(false).Tools[^1]);
        using var agent = new HttpClient();
        agent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tool.BearerToken);
        using var init = await Post("""{"jsonrpc":"2.0","method":"initialize","id":800}""");
        using var ready = await Post("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
        var original = Post("""{"jsonrpc":"2.0","method":"tools/list","id":"original"}""");
        var upstreamId = await endpoint.Started.Task.WaitAsync(ct);
        var unrelated = Post("""{"jsonrpc":"2.0","method":"ping","id":901}""");
        await endpoint.Ping.Task.WaitAsync(ct);
        using var notification = await Post("""{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":"original"}}""");
        using var stopped = await original.WaitAsync(ct);
        var notice = await endpoint.Notice.Task.WaitAsync(ct);
        if (checkEndpoint)
        {
            notice.Id.ShouldEqual(upstreamId);
            notice.Session.ShouldEqual("the-session");
            notice.Protocol.ShouldEqual("2025-03-26");
        }
        else
        {
            stopped.IsSuccessStatusCode.ShouldBeFalse();
            unrelated.IsCompleted.ShouldBeFalse();
        }
        endpoint.Release.SetResult();
        using var finished = await unrelated.WaitAsync(ct);
        var answer = JsonNode.Parse(await finished.Content.ReadAsStringAsync(ct));
        answer!["id"]!.GetValue<int>().ShouldEqual(901);
        answer["result"].ShouldNotBeNull();

        async Task<HttpResponseMessage> Post(string body)
        {
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            return await agent.PostAsync(tool.Url, content, ct);
        }
    }

    sealed class Endpoint : HttpMessageHandler
    {
        internal TaskCompletionSource<long> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Ping { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource<(long Id, string Session, string Protocol)> Notice { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
            switch (body["method"]!.ToString())
            {
                case "initialize":
                    var init = an_oauth_server.Json("""{"jsonrpc":"2.0","id":1,"result":{"protocolVersion":"2025-03-26"}}""");
                    init.Headers.Add("Mcp-Session-Id", "the-session");
                    return init;
                case "tools/list":
                    Started.SetResult(body["id"]!.GetValue<long>());
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                    break;
                case "ping":
                    Ping.SetResult();
                    await Release.Task.WaitAsync(cancellationToken);
                    return an_oauth_server.Json(new JsonObject { ["id"] = body["id"]!.DeepClone(), ["jsonrpc"] = "2.0", ["result"] = new JsonObject() }.ToJsonString());
                case "notifications/cancelled":
                    Notice.SetResult((body["params"]!["requestId"]!.GetValue<long>(), request.Headers.GetValues("Mcp-Session-Id").Single(), request.Headers.GetValues("MCP-Protocol-Version").Single()));
                    break;
            }
            return new HttpResponseMessage(HttpStatusCode.Accepted);
        }
    }
}
