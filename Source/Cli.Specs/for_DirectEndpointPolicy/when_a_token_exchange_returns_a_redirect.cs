// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using System.Text;
using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.for_DirectEndpointPolicy;

public class when_a_token_exchange_returns_a_redirect
{
    [Theory]
    [InlineData(307)]
    [InlineData(308)]
    public async Task should_not_forward_the_exchange(int status)
    {
        using var origin = new TcpListener(IPAddress.Loopback, 0);
        using var destination = new TcpListener(IPAddress.Loopback, 0);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        origin.Start();
        destination.Start();
        var issuer = new Uri($"http://{origin.LocalEndpoint}/");
        var endpoints = new DirectEndpoints(issuer, new(issuer, "authorize"), new(issuer, "token"), new(issuer, "revoke"));
        using var http = DirectLoginFlow.CreateHttp();
        var provider = new DirectTokenProvider(Substitute.For<IDirectSecretStore>(), Substitute.For<IDirectRefreshLock>(), new DirectDiscovery(http), http, issuer);
        var authorization = new Dictionary<string, string> { ["code"] = "example-code" };
        var exchange = provider.Exchange(endpoints, DirectTarget.Create("https://direct.example", null), authorization, null, timeout.Token);
        using var peer = await origin.AcceptTcpClientAsync(timeout.Token);
        await using var stream = peer.GetStream();
        using var reader = new StreamReader(stream, leaveOpen: true);
        var length = 0;
        while (await reader.ReadLineAsync(timeout.Token) is { Length: > 0 } header)
        {
            if (header.StartsWith("Content-Length: ", StringComparison.OrdinalIgnoreCase))
            {
                length = int.Parse(header["Content-Length: ".Length..], System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        var body = new char[length];
        await reader.ReadBlockAsync(body.AsMemory(), timeout.Token);
        new string(body).ShouldContain("code=example-code");
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status} Redirect\r\nLocation: http://{destination.LocalEndpoint}/next\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), timeout.Token);

        (await Catch.Exception(async () => await exchange)).ShouldBeOfExactType<DirectAuthError>();
        destination.Pending().ShouldBeFalse();
    }
}
