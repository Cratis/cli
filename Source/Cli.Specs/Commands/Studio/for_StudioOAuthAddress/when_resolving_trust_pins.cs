// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Studio.given;

namespace Cratis.Cli.Commands.Studio.for_StudioOAuthAddress;

public class when_resolving_trust_pins
{
    [Theory]
    [InlineData("https://site.example", null, "https://issuer.example/", false, 1)]
    [InlineData("https://site.example", "https://other.example/mcp", null, false, 0)]
    [InlineData("https://site.example", "https://other.example/mcp", "https://issuer.example/", true, 0)]
    [InlineData("https://app.cratis.studio", null, null, true, 1)]
    public async Task should_trust_only_the_hosted_pair_or_independent_pins(string site, string? resource, string? issuer, bool accepted, int requests)
    {
        var server = new an_oauth_server(request =>
        {
            request.RequestUri!.AbsoluteUri.ShouldEqual(site + "/api/builders/session");
            var advertised = site == "https://app.cratis.studio" ? "https://mcp.cratis.studio/mcp" : "https://other.example/mcp";
            return an_oauth_server.Json($$"""{"tools":[{"name":"studio","url":"{{advertised}}"}]}""");
        });
        using var http = new HttpClient(server);
        var resolve = new StudioOAuthAddress(http);
        var error = await Catch.Exception(() => resolve.Resolve(new() { Url = site, Organization = "org" }, resource, issuer, CancellationToken.None));
        if (accepted) error.ShouldBeNull();
        else error.ShouldBeOfExactType<StudioMcpError>();
        server.Requests.ShouldEqual(requests);
    }
}
