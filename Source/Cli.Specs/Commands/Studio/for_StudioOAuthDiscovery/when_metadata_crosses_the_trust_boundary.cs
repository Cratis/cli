// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Cratis.Cli.Commands.Studio.given;

namespace Cratis.Cli.Commands.Studio.for_StudioOAuthDiscovery;

public class when_metadata_crosses_the_trust_boundary
{
    [Theory]
    [InlineData("different resource", 2)]
    [InlineData("unexpected authorization server", 2)]
    [InlineData("different issuer in issuer document", 3)]
    [InlineData("cross-origin metadata", 1)]
    [InlineData("redirected metadata", 2)]
    public async Task should_refuse_discovery_before_contacting_any_untrusted_destination(string violation, int allowedRequests)
    {
        var server = new an_oauth_server(request => Respond(request.RequestUri!, violation));
        using var http = new HttpClient(server);
        var error = await Catch.Exception(() => new StudioOAuthDiscovery(http).Discover(an_oauth_server.Binding, CancellationToken.None));
        error.ShouldBeOfExactType<StudioMcpError>();
        server.Requests.ShouldEqual(allowedRequests);
    }

    [Fact]
    public void the_production_discovery_transport_must_not_follow_redirects()
    {
        using var transport = StudioOAuthHttp.Transport();
        transport.AllowAutoRedirect.ShouldBeFalse();
    }

    static HttpResponseMessage Respond(Uri uri, string violation)
    {
        var binding = an_oauth_server.Binding;
        if (uri.AbsoluteUri == binding.Resource)
        {
            var address = violation == "cross-origin metadata" ? "https://other.example/meta" : "https://tools.example/meta";
            var challenge = new HttpResponseMessage(HttpStatusCode.Unauthorized);
            challenge.Headers.WwwAuthenticate.Add(new AuthenticationHeaderValue("Bearer", $"resource_metadata=\"{address}\""));
            return challenge;
        }
        if (uri.AbsoluteUri == "https://tools.example/meta")
        {
            if (violation == "redirected metadata") return new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri("https://other.example/meta") } };
            return an_oauth_server.Json(JsonSerializer.Serialize(new
            {
                resource = violation == "different resource" ? "https://other.example/mcp" : binding.Resource,
                authorization_servers = new[] { violation == "unexpected authorization server" ? "https://other.example/" : binding.Issuer },
                scopes_supported = new[] { "studio:mcp:read", "studio:mcp:write" }
            }));
        }
        if (uri.AbsoluteUri == "https://issuer.example/.well-known/oauth-authorization-server")
        {
            return an_oauth_server.Json("""{"issuer":"https://other.example/","response_types_supported":["code"],"code_challenge_methods_supported":["S256"],"authorization_endpoint":"https://issuer.example/auth","token_endpoint":"https://issuer.example/token"}""");
        }
        throw new InvalidOperationException("Unexpected discovery destination.");
    }
}
