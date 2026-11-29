// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Studio.given;

namespace Cratis.Cli.Commands.Studio.for_StudioMcpClient;

public class when_the_token_has_expired : Specification
{
    Server _server;
    JsonNode? _answer;
    int _refreshes;

    void Establish() => _server = new();

    async Task Because()
    {
        using var http = new HttpClient(_server);
        var count = 0;
        var issuer = new an_oauth_server(_ => an_oauth_server.Json(JsonSerializer.Serialize(new { token_type = "Bearer", access_token = $"token-{++count}", refresh_token = "rotated", expires_in = 900 })));
        using var tokens = new HttpClient(issuer);
        var provider = issuer.Provider(tokens, await an_oauth_server.Seed());
        _answer = await new StudioMcpClient(http, new Uri(an_oauth_server.Binding.Resource), provider.Access).Call("studio_get_structure", [], CancellationToken.None);
        _refreshes = issuer.Requests;
    }

    [Fact] void should_exchange_the_credential_again() => _refreshes.ShouldEqual(2);
    [Fact] void should_retry_the_same_tool_call_once() => _server.Calls.Distinct().Count().ShouldEqual(1);
    [Fact] void should_send_exactly_two_tool_calls() => _server.Calls.Count.ShouldEqual(2);
    [Fact] void should_answer_with_the_renewed_token() => _answer!["ok"]!.GetValue<bool>().ShouldBeTrue();

    sealed class Server : HttpMessageHandler
    {
        public List<string> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var message = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
            if (message["id"] is null) return new HttpResponseMessage(HttpStatusCode.Accepted);
            var result = new JsonObject { ["protocolVersion"] = "2025-06-18" };
            if (message["method"]!.GetValue<string>() == "tools/call")
            {
                Calls.Add(message.ToJsonString());
                if (request.Headers.Authorization?.Parameter != "token-2") return new HttpResponseMessage(HttpStatusCode.Unauthorized);
                result["content"] = new JsonArray();
                result["structuredContent"] = new JsonObject { ["ok"] = true };
            }

            return Json(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = message["id"]!.DeepClone(), ["result"] = result }.ToJsonString());
        }

        static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }
}
