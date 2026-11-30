// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace Cratis.Cli.Commands.Build.for_BuildBridgeLifetime;

public class when_the_build_loop_runs_slice_work : given.a_builder_client
{
    const string Chat = $"work/{given.an_order.SliceId}/ai/chat";

    HttpStatusCode _duringWork;
    HttpStatusCode _afterWork;
    string? _tokenAtWorkEnd;

    void Establish()
    {
        _studio.Answer("connect", HttpStatusCode.OK, """{ "name": "Build box", "protocolVersion": 1, "leaseSeconds": 90 }""");
        _studio.Answer("work", HttpStatusCode.OK, Work);
        _studio.Answer($"work/{given.an_order.SliceId}/outcome", HttpStatusCode.OK, """{ "settled": "built" }""");
    }

    async Task Because()
    {
        using var guard = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var bridge = StudioAiBridge.Start(_client, _ => { });
        using var agent = new HttpClient();
        var workToken = string.Empty;
        var loop = new BuildLoop(
            _client,
            async (order, _, cancellationToken) =>
            {
                workToken = bridge.Environment()["OPENAI_API_KEY"];
                _duringWork = await Post(agent, bridge.Url, workToken, cancellationToken);
                return new JsonObject { ["kind"] = BuildOutcomes.Built, ["orderId"] = order.OrderId };
            },
            _ => { },
            binding: work =>
            {
                if (work is null) _tokenAtWorkEnd = bridge.Environment()["OPENAI_API_KEY"];
            })
        {
            Ai = bridge
        };

        await loop.Run(BuilderManifests.For(null, "generator"), once: true, guard.Token);
        _afterWork = await Post(agent, bridge.Url, workToken, guard.Token);
    }

    static async Task<HttpStatusCode> Post(HttpClient client, string bridgeUrl, string token, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, $"{bridgeUrl}/v1/chat/completions")
        {
            Content = new StringContent("""{"messages":[{"role":"user","content":"Hi"}]}""", Encoding.UTF8, "application/json")
        };
        if (token.Length > 0) message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(message, cancellationToken);
        return response.StatusCode;
    }

    [Fact] void should_accept_agent_traffic_during_the_slice() => _duringWork.ShouldEqual(HttpStatusCode.OK);
    [Fact] void should_route_to_the_claimed_order() => JsonNode.Parse(_studio.BodiesTo(Chat).Single())!["orderId"]!.GetValue<string>().ShouldEqual(given.an_order.OrderId);
    [Fact] void should_stop_exporting_the_credential_when_work_ends() => _tokenAtWorkEnd.ShouldEqual(string.Empty);
    [Fact] void should_refuse_the_credential_after_work() => _afterWork.ShouldEqual(HttpStatusCode.Unauthorized);
}
