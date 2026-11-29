// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.IO.Pipelines;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Studio.given;

namespace Cratis.Cli.Commands.Studio.for_StudioMcpClient;

public class when_negotiating_a_streaming_session
{
    [Fact]
    public async Task should_use_the_negotiated_version_and_finish_before_the_event_stream_closes()
    {
        var pipe = new Pipe();
        var count = 0;
        using var http = new HttpClient(new an_oauth_server(request =>
        {
            if (++count == 1)
            {
                request.Headers.Contains("MCP-Protocol-Version").ShouldBeFalse();
                request.Headers.Contains("Mcp-Session-Id").ShouldBeFalse();
                var initialize = an_oauth_server.Json("""{"jsonrpc":"2.0","id":1,"result":{"protocolVersion":"2025-03-26"}}""");
                initialize.Headers.Add("Mcp-Session-Id", "session");
                return initialize;
            }
            request.Headers.GetValues("MCP-Protocol-Version").Single().ShouldEqual("2025-03-26");
            request.Headers.GetValues("Mcp-Session-Id").Single().ShouldEqual("session");
            if (count == 2) return new HttpResponseMessage(HttpStatusCode.Accepted);
            var content = new StreamContent(pipe.Reader.AsStream());
            content.Headers.ContentType = new MediaTypeHeaderValue("text/event-stream");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        }));
        var token = TestContext.Current.CancellationToken;
        var client = new StudioMcpClient(http, new Uri(an_oauth_server.Binding.Resource), (_, _) => Task.FromResult("fixture")) { Deadline = TimeSpan.FromSeconds(5) };
        var rpc = new StudioAgentRpc(client, new StudioAgentAdmission());
        await rpc.Dispatch(JsonNode.Parse("""{"method":"initialize","id":25,"params":{"protocolVersion":"2025-11-25"}}""")!.AsObject(), token);
        await rpc.Dispatch(new() { ["method"] = "notifications/initialized" }, token);
        await pipe.Writer.WriteAsync(Encoding.UTF8.GetBytes("data:\n\ndata: {\"jsonrpc\":\"2.0\",\"id\":2,\"result\":{\"tools\":[]}}\r\r"), token);
        try
        {
            var reply = await rpc.Dispatch(new() { ["method"] = "tools/list", ["id"] = 26 }, token);
            reply!["result"]!["tools"].ShouldNotBeNull();
            count.ShouldEqual(3);
        }
        finally
        {
            await pipe.Writer.CompleteAsync();
        }
    }

    [Theory]
    [InlineData("comment bytes")]
    [InlineData("empty events")]
    [InlineData("reflected bearer")]
    public async Task should_refuse_an_unsafe_or_over_budget_event_stream(string scenario)
    {
        var prefix = scenario switch
        {
            "comment bytes" => ":" + new string('é', 3000) + "\n",
            "empty events" => string.Concat(Enumerable.Repeat("data:\n\n", 257)),
            _ => string.Empty
        };
        var note = scenario == "reflected bearer" ? "credential-marker" : "ok";
        using var content = new StringContent(prefix + $$"""data: {"jsonrpc":"2.0","id":1,"result":{"note":"{{note}}"} }""" + "\n\n", Encoding.UTF8, "text/event-stream");
        var failure = await Catch.Exception(() => new StudioResponse(4096, "credential-marker").Read(content, 1, TestContext.Current.CancellationToken));
        failure.ShouldBeOfExactType<StudioMcpError>();
        failure!.ToString().ShouldNotContain("credential-marker");
    }

    [Theory]
    [InlineData(true, "\r\n", "")]
    [InlineData(false, "\r\n", "")]
    [InlineData(true, "\r", "x")]
    [InlineData(false, "\r", "x")]
    public async Task should_charge_only_bytes_through_the_final_delimiter(bool exactBudget, string delimiter, string following)
    {
        var text = "\uFEFFdata: {\"jsonrpc\":\"2.0\",\"id\":1,\"result\":{}}\r\n" + delimiter;
        using var content = new ByteArrayContent(Encoding.UTF8.GetBytes(text + following));
        content.Headers.ContentType = new MediaTypeHeaderValue("text/event-stream");
        var limit = Encoding.UTF8.GetByteCount(text) - (exactBudget ? 0 : 1);
        var failure = await Catch.Exception(() => new StudioResponse(limit, "fixture").Read(content, 1, TestContext.Current.CancellationToken));
        if (exactBudget) failure.ShouldBeNull();
        else failure.ShouldBeOfExactType<StudioMcpError>();
    }

    [Fact]
    public async Task malformed_nested_properties_must_not_enter_host_diagnostics()
    {
        using var content = new StringContent("""{"jsonrpc":"2.0","id":1,"result":{"nested":{"sensitive-marker":1,"sensitive-marker":2}}}""");
        var failure = await Catch.Exception(() => new StudioResponse(4096, "fixture").Read(content, 1, TestContext.Current.CancellationToken));
        failure.ShouldBeOfExactType<StudioMcpError>();
        failure!.ToString().ShouldNotContain("sensitive-marker");
    }
}
