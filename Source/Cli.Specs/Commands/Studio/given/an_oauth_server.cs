// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text;
using Cratis.Cli.Commands.Direct;
using Cratis.Cli.for_WindowsDirectSecrets.given;

namespace Cratis.Cli.Commands.Studio.given;

internal sealed class an_oauth_server(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    internal static StudioMcpBinding Binding { get; } = new("https://studio.example/", "org", "https://tools.example/mcp", "https://issuer.example/", StudioMcpBinding.PublicClient);
    internal int Requests { get; private set; }
    internal string Body { get; private set; } = string.Empty;

    internal static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    internal static async Task<StudioMcpGrants> Seed()
    {
        var grants = new StudioMcpGrants(new WindowsStudioSecrets(new a_fake_credential_api()));
        await grants.Save(new(1, Binding, StudioMcpBinding.RequestedScopes, "original"), CancellationToken.None);
        return grants;
    }

    internal StudioMcpTokens Provider(HttpClient http, StudioMcpGrants grants)
    {
        var gate = Substitute.For<IDirectRefreshLock>();
        gate.Acquire(Binding.Key, CancellationToken.None).Returns(Task.FromResult(Substitute.For<IAsyncDisposable>()));
        return new(Binding, grants, gate, Endpoint(http).Refresh);
    }

    internal StudioTokenEndpoint Endpoint(HttpClient http) => new(http, new Uri("https://issuer.example/token"), Binding);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests++;
        if (request.Content is not null) Body = await request.Content.ReadAsStringAsync(cancellationToken);
        return respond(request);
    }
}
