// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace Cratis.Cli.Commands.Build.for_BuildBridgeLifetime;

public class when_posts_compete_for_bridge_resources
{
    const int Limit = 256;
    const string Chat = $"work/{given.an_order.SliceId}/ai/chat";
    const string AiBody = """{"messages":[{"role":"user","content":"Hi"}]}""";
    const string McpBody = """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""";

    public enum Bridge
    {
        Studio,
        Mcp
    }

    public enum WorkEnd
    {
        LeaseLost,
        Unbound
    }

    [Theory]
    [InlineData(Bridge.Studio)]
    [InlineData(Bridge.Mcp)]
    public async Task should_refuse_oversize_and_excess_posts_and_reopen_capacity_after_timeout(Bridge bridge)
    {
        var useAi = bridge == Bridge.Studio;
        using var guard = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        guard.CancelAfter(TimeSpan.FromSeconds(15));
        using var studio = new given.a_fake_studio();
        using var upstream = new HttpClient(studio);
        var builder = new StudioBuilderClient(upstream, new Uri("https://studio.example"), "acme");
        builder.Authenticate(given.a_builder_client.BuilderId, given.a_builder_client.Token);
        var clock = new RequestClock();
        var budgets = new BridgeRequestBodies(Limit, 1, TimeSpan.FromMilliseconds(250), clock);
        await using var ai = useAi ? StudioAiBridge.Start(builder, _ => { }, budgets) : null;
        await using var mcp = useAi ? null : for_McpHttpBridge.given.a_bridged_server.Start(budgets);
        ai?.Bind(given.an_order.SliceId, given.an_order.OrderId, guard.Token);
        var tool = mcp is null ? null : for_McpHttpBridge.given.a_bridged_server.Describe(mcp);
        var url = new Uri(tool is null ? $"{ai!.Url}/v1/chat/completions" : tool.Url!);
        var token = tool is null ? ai!.Token() : tool.BearerToken!;
        var body = useAi ? AiBody : McpBody;
        var oversized = body.PadRight(Limit + 1);

        using var declared = await OpenPost(url, token, $"Content-Length: {oversized.Length}\r\n\r\n", guard.Token);
        (await Status(declared, guard.Token)).ShouldEqual(HttpStatusCode.RequestEntityTooLarge);

        using var chunked = await OpenPost(url, token, "Transfer-Encoding: chunked\r\n\r\n", guard.Token);
        _ = await clock.Next(guard.Token);
        await chunked.GetStream().WriteAsync(Encoding.ASCII.GetBytes($"{oversized.Length:X}\r\n{oversized}\r\n0\r\n\r\n"), guard.Token);
        (await Status(chunked, guard.Token)).ShouldEqual(HttpStatusCode.RequestEntityTooLarge);

        using var stalled = await OpenPost(url, token, $"Content-Length: {body.Length}\r\n\r\n", guard.Token);
        var expire = await clock.Next(guard.Token);
        using var excess = await Post(url, token, body, guard.Token);
        excess.StatusCode.ShouldEqual(HttpStatusCode.ServiceUnavailable);
        expire();
        (await Status(stalled, guard.Token)).ShouldEqual(HttpStatusCode.RequestTimeout);

        using var accepted = await Post(url, token, body, guard.Token);
        accepted.StatusCode.ShouldEqual(HttpStatusCode.OK);
        if (useAi)
        {
            studio.BodiesTo(Chat).ShouldContainSingleItem();
        }
        else
        {
            var response = JsonNode.Parse(await accepted.Content.ReadAsStringAsync(guard.Token));
            response!["result"]!["received"]!.GetValue<int>().ShouldEqual(1);
        }
    }

    [Fact]
    public async Task should_cancel_the_retired_upload_even_before_its_read_deadline()
    {
        using var guard = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        guard.CancelAfter(TimeSpan.FromSeconds(15));
        using var studio = new given.a_fake_studio();
        using var upstream = new HttpClient(studio);
        var builder = new StudioBuilderClient(upstream, new Uri("https://studio.example"), "acme");
        builder.Authenticate(given.a_builder_client.BuilderId, given.a_builder_client.Token);
        var clock = new RequestClock();
        await using var ai = StudioAiBridge.Start(builder, _ => { }, new BridgeRequestBodies(Limit, 1, clock: clock));
        ai.Bind(given.an_order.SliceId, given.an_order.OrderId, guard.Token);
        var url = new Uri($"{ai.Url}/v1/chat/completions");
        using var stalled = await OpenPost(url, ai.Token(), $"Content-Length: {AiBody.Length}\r\n\r\n", guard.Token);
        _ = await clock.Next(guard.Token);

        ai.Bind(given.an_order.GoneSliceId, "next-order", guard.Token);
        (await Status(stalled, guard.Token)).ShouldEqual(HttpStatusCode.Conflict);
        using var accepted = await Post(url, ai.Token(), AiBody, guard.Token);
        accepted.StatusCode.ShouldEqual(HttpStatusCode.OK);
        studio.Requests.Single().Path.ShouldEqual($"work/{given.an_order.GoneSliceId}/ai/chat");
    }

    [Theory]
    [InlineData(Bridge.Studio)]
    [InlineData(Bridge.Mcp)]
    public async Task should_close_an_incomplete_unauthorized_post_without_delaying_other_calls(Bridge bridge)
    {
        var useAi = bridge == Bridge.Studio;
        using var guard = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        guard.CancelAfter(TimeSpan.FromSeconds(5));
        using var studio = new given.a_fake_studio();
        using var upstream = new HttpClient(studio);
        var builder = new StudioBuilderClient(upstream, new Uri("https://studio.example"), "acme");
        builder.Authenticate(given.a_builder_client.BuilderId, given.a_builder_client.Token);
        var budgets = new BridgeRequestBodies(Limit, 1);
        await using var ai = useAi ? StudioAiBridge.Start(builder, _ => { }, budgets) : null;
        await using var mcp = useAi ? null : for_McpHttpBridge.given.a_bridged_server.Start(budgets);
        ai?.Bind(given.an_order.SliceId, given.an_order.OrderId, guard.Token);
        var tool = mcp is null ? null : for_McpHttpBridge.given.a_bridged_server.Describe(mcp);
        var url = new Uri(tool is null ? $"{ai!.Url}/v1/chat/completions" : tool.Url!);
        var token = tool is null ? ai!.Token() : tool.BearerToken!;

        using var stalled = await OpenPost(url, "invalid", "Content-Length: 1000000\r\n\r\n{", guard.Token);
        using var reader = new StreamReader(stalled.GetStream());
        (await Status(reader, guard.Token)).ShouldEqual(HttpStatusCode.Unauthorized);

        using var accepted = await Post(url, token, useAi ? AiBody : McpBody, guard.Token);
        accepted.StatusCode.ShouldEqual(HttpStatusCode.OK);

        // The response must finish without the caller ever supplying the rest of its upload.
        _ = await reader.ReadToEndAsync(guard.Token);
    }

    [Theory]
    [InlineData(WorkEnd.LeaseLost)]
    [InlineData(WorkEnd.Unbound)]
    public async Task should_cancel_an_upload_and_refuse_its_token_when_work_ends(WorkEnd workEnd)
    {
        using var guard = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        guard.CancelAfter(TimeSpan.FromSeconds(10));
        using var lease = new CancellationTokenSource();
        using var studio = new given.a_fake_studio();
        using var upstream = new HttpClient(studio);
        var builder = new StudioBuilderClient(upstream, new Uri("https://studio.example"), "acme");
        builder.Authenticate(given.a_builder_client.BuilderId, given.a_builder_client.Token);
        var clock = new RequestClock();
        await using var ai = StudioAiBridge.Start(builder, _ => { }, new BridgeRequestBodies(Limit, 2, clock: clock));
        ai.Bind(given.an_order.SliceId, given.an_order.OrderId, lease.Token);
        var url = new Uri($"{ai.Url}/v1/chat/completions");
        var token = ai.Token();
        using var accepted = await Post(url, token, AiBody, guard.Token);
        accepted.StatusCode.ShouldEqual(HttpStatusCode.OK);
        _ = await clock.Next(guard.Token);
        using var stalled = await OpenPost(url, token, $"Content-Length: {AiBody.Length}\r\n\r\n", guard.Token);
        _ = await clock.Next(guard.Token);

        if (workEnd == WorkEnd.LeaseLost) await lease.CancelAsync();
        else ai.Bind(null, null, guard.Token);

        (await Status(stalled, guard.Token)).ShouldEqual(HttpStatusCode.Conflict);
        using var refused = await Post(url, token, AiBody, guard.Token);
        refused.StatusCode.ShouldEqual(HttpStatusCode.Unauthorized);
        studio.BodiesTo(Chat).ShouldContainSingleItem();
    }

    static async Task<TcpClient> OpenPost(Uri url, string token, string framing, CancellationToken guard)
    {
        var client = new TcpClient();
        try
        {
            await client.ConnectAsync(url.Host, url.Port, guard);
            var headers = $"POST {url.PathAndQuery} HTTP/1.1\r\nHost: {url.Authority}\r\nAuthorization: Bearer {token}\r\n{framing}";
            await client.GetStream().WriteAsync(Encoding.ASCII.GetBytes(headers), guard);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    static async Task<HttpStatusCode> Status(TcpClient client, CancellationToken guard)
    {
        using var reader = new StreamReader(client.GetStream(), leaveOpen: true);
        return await Status(reader, guard);
    }

    static async Task<HttpStatusCode> Status(StreamReader reader, CancellationToken guard)
    {
        var statusLine = await reader.ReadLineAsync(guard);
        return (HttpStatusCode)int.Parse(statusLine!.Split(' ')[1], System.Globalization.CultureInfo.InvariantCulture);
    }

    static async Task<HttpResponseMessage> Post(Uri url, string token, string body, CancellationToken guard)
    {
        using var client = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request, guard);
    }

    sealed class RequestClock : TimeProvider
    {
        readonly Channel<Action> _deadlines = Channel.CreateUnbounded<Action>();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _deadlines.Writer.TryWrite(() => callback(state));
            return base.CreateTimer(callback, state, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        internal ValueTask<Action> Next(CancellationToken guard) => _deadlines.Reader.ReadAsync(guard);
    }
}
