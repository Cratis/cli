// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.IO.Pipelines;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Build;
using Cratis.Cli.Commands.Studio.given;

namespace Cratis.Cli.Commands.Studio.for_StudioAgentHost;

public class when_cancelling_an_acp_call
{
    [Fact]
    public Task should_forward_cancellation_during_body_read_and_preserve_the_whole_batch() => Run("cancel");

    [Theory]
    [InlineData("bearer")]
    [InlineData("budget")]
    public Task should_return_a_per_call_error_and_preserve_the_concurrent_success(string failure) => Run(failure);

    static async Task Run(string scenario)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var ct = timeout.Token;
        var endpoint = new Endpoint();
        using var upstream = new HttpClient(endpoint);
        var client = new StudioMcpClient(upstream, new Uri(an_oauth_server.Binding.Resource), (_, _) => Task.FromResult("test-access")) { ResponseLimit = 512 };
        await using var pipe = new StudioAgentPipe(new StudioAgentRpc(client, new StudioAgentAdmission()).Dispatch);
        var binary = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "Cratis.Cli.exe" : "Cratis.Cli");
        await using var bridge = McpHttpBridge.Start(binary, ["studio", "_bridge", "--pipe", pipe.Id.ToString("N")], AppContext.BaseDirectory);
        var tool = bridge.Describe(Build.given.a_session.With(false).Tools[^1]);
        using var agent = new HttpClient();
        agent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tool.BearerToken);
        using var init = await Post("""{"jsonrpc":"2.0","method":"initialize","id":800}""");
        using var ready = await Post("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
        var batch = Post("""[{"jsonrpc":"2.0","method":"tools/list","id":"original"},{"jsonrpc":"2.0","method":"ping","id":901}]""");
        var upstreamId = await endpoint.Started.Task.WaitAsync(ct);
        await endpoint.Ping.Task.WaitAsync(ct);
        if (scenario == "cancel")
        {
            using var notification = await Post("""{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":"original"}}""");
            var notice = await endpoint.Notice.Task.WaitAsync(ct);
            notice.Id.ShouldEqual(upstreamId);
            notice.Session.ShouldEqual("the-session");
            notice.Protocol.ShouldEqual("2025-03-26");
            notice.Bearer.ShouldEqual("test-access");
            batch.IsCompleted.ShouldBeFalse();
        }
        var note = scenario switch { "budget" => new string('x', 1024), "bearer" => "test-access", _ => "ok" };
        await endpoint.Body.Writer.WriteAsync(Encoding.UTF8.GetBytes($$"""data: {"jsonrpc":"2.0","id":{{upstreamId}},"result":{"note":"{{note}}"} }""" + "\n\n"), ct);
        await endpoint.Body.Writer.CompleteAsync();
        endpoint.Release.SetResult();
        using var finished = await batch.WaitAsync(ct);
        finished.IsSuccessStatusCode.ShouldBeTrue();
        var answers = JsonNode.Parse(await finished.Content.ReadAsStringAsync(ct))!.AsArray();
        answers.Count.ShouldEqual(2);
        answers[0]!["id"]!.GetValue<string>().ShouldEqual("original");
        answers[0]![scenario == "cancel" ? "result" : "error"].ShouldNotBeNull();
        answers[1]!["id"]!.GetValue<int>().ShouldEqual(901);
        answers[1]!["result"].ShouldNotBeNull();

        async Task<HttpResponseMessage> Post(string body)
        {
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            return await agent.PostAsync(tool.Url, content, ct);
        }
    }

    sealed class Endpoint : HttpMessageHandler
    {
        internal Pipe Body { get; } = new();
        internal TaskCompletionSource<long> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Ping { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource<(long Id, string Session, string Protocol, string Bearer)> Notice { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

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
                    var content = new StreamContent(Body.Reader.AsStream());
                    content.Headers.ContentType = new MediaTypeHeaderValue("text/event-stream");
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
                case "ping":
                    Ping.SetResult();
                    await Release.Task.WaitAsync(cancellationToken);
                    return an_oauth_server.Json(new JsonObject { ["id"] = body["id"]!.DeepClone(), ["jsonrpc"] = "2.0", ["result"] = new JsonObject() }.ToJsonString());
                case "notifications/cancelled":
                    Notice.SetResult((body["params"]!["requestId"]!.GetValue<long>(), request.Headers.GetValues("Mcp-Session-Id").Single(), request.Headers.GetValues("MCP-Protocol-Version").Single(), request.Headers.Authorization!.Parameter!));
                    break;
            }
            return new HttpResponseMessage(HttpStatusCode.Accepted);
        }
    }
}
