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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_refuse_oversize_and_excess_posts_and_reopen_capacity_after_timeout(bool useAi)
    {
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

        using var declared = await OpenPost(url, token, $"Content-Length: {oversized.Length}\r\n", guard.Token);
        (await Status(declared, guard.Token)).ShouldEqual(HttpStatusCode.RequestEntityTooLarge);

        using var chunked = await OpenPost(url, token, "Transfer-Encoding: chunked\r\n", guard.Token);
        _ = await clock.Next(guard.Token);
        await chunked.GetStream().WriteAsync(Encoding.ASCII.GetBytes($"{oversized.Length:X}\r\n{oversized}\r\n0\r\n\r\n"), guard.Token);
        (await Status(chunked, guard.Token)).ShouldEqual(HttpStatusCode.RequestEntityTooLarge);

        using var stalled = await OpenPost(url, token, $"Content-Length: {body.Length}\r\n", guard.Token);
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
        using var stalled = await OpenPost(url, ai.Token(), $"Content-Length: {AiBody.Length}\r\n", guard.Token);
        _ = await clock.Next(guard.Token);

        ai.Bind(given.an_order.GoneSliceId, "next-order", guard.Token);
        (await Status(stalled, guard.Token)).ShouldEqual(HttpStatusCode.Conflict);
        using var accepted = await Post(url, ai.Token(), AiBody, guard.Token);
        accepted.StatusCode.ShouldEqual(HttpStatusCode.OK);
        studio.Requests.Single().Path.ShouldEqual($"work/{given.an_order.GoneSliceId}/ai/chat");
    }

    static async Task<TcpClient> OpenPost(Uri url, string token, string framing, CancellationToken guard)
    {
        var client = new TcpClient();
        try
        {
            await client.ConnectAsync(url.Host, url.Port, guard);
            var headers = $"POST {url.PathAndQuery} HTTP/1.1\r\nHost: {url.Authority}\r\nAuthorization: Bearer {token}\r\n{framing}\r\n";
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
        var line = await reader.ReadLineAsync(guard);
        return (HttpStatusCode)int.Parse(line!.Split(' ')[1], System.Globalization.CultureInfo.InvariantCulture);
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
