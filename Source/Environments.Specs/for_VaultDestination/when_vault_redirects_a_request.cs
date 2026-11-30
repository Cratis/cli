// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using System.Text;
using Cratis.Environments.for_VaultDestination.given;
using Cratis.Environments.Secrets;

namespace Cratis.Environments.for_VaultDestination;

[Collection(EnvironmentSpecsCollection.Name)]
public class when_vault_redirects_a_request : Specification
{
    [Theory]
    [InlineData("token", Surface.Provider, "GET /v1/secret/data/fixture", typeof(SecretNotAvailableException))]
    [InlineData("approle", Surface.Provider, "POST /v1/auth/approle/login", typeof(EnvironmentException))]
    [InlineData("kubernetes", Surface.Provider, "POST /v1/auth/kubernetes/login", typeof(EnvironmentException))]
    [InlineData("approle", Surface.Address, "POST /v1/auth/approle/login", typeof(EnvironmentException))]
    [InlineData("kubernetes", Surface.Address, "POST /v1/auth/kubernetes/login", typeof(EnvironmentException))]
    [InlineData("approle", Surface.HttpClient, "POST /v1/auth/approle/login", typeof(EnvironmentException))]
    public async Task should_fail_after_one_request_without_contacting_the_redirect_target(string mode, Surface surface, string requestLine, Type failure)
    {
        using var origin = new TcpListener(IPAddress.Loopback, 0);
        using var target = new TcpListener(IPAddress.Loopback, 0);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        origin.Start();
        target.Start();
        var request = Send(mode, origin.LocalEndpoint, surface, deadline.Token);
        using var peer = await origin.AcceptTcpClientAsync(deadline.Token);
        await using var stream = peer.GetStream();
        using var reader = new StreamReader(stream, leaveOpen: true);
        var firstLine = await reader.ReadLineAsync(deadline.Token);
        while (await reader.ReadLineAsync(deadline.Token) is { Length: > 0 }) { }
        var redirect = $"HTTP/1.1 307 Temporary Redirect\r\nLocation: http://{target.LocalEndpoint}/next\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(redirect), deadline.Token);
        var error = await Catch.Exception(async () => await request);

        (firstLine?.StartsWith(requestLine + " ", StringComparison.Ordinal) ?? false).ShouldBeTrue();
        origin.Pending().ShouldBeFalse();
        target.Pending().ShouldBeFalse();
        error.GetType().ShouldEqual(failure);
    }

    public enum Surface
    {
        Provider,
        Address,
        HttpClient
    }

    static async Task Send(string mode, EndPoint endpoint, Surface surface, CancellationToken cancellationToken)
    {
        using var setup = new VaultScenario(mode);
        setup.Variables["CRATIS_VAULT_ALLOW_HTTP"] = "1";
        setup.Variables["VAULT_ADDR"] = $"http://{endpoint}";
        var names = setup.Variables.Keys.Concat(["VAULT_TOKEN", "VAULT_ROLE_ID", "VAULT_AUTH_MOUNT", "VAULT_NAMESPACE"]).Distinct();
        var previous = names.ToDictionary(name => name, Environment.GetEnvironmentVariable);
        try
        {
            foreach (var name in previous.Keys)
            {
                Environment.SetEnvironmentVariable(name, setup.Variables.GetValueOrDefault(name));
            }

            var address = new Uri($"http://{endpoint}");
            switch (surface)
            {
                case Surface.Address:
                    await VaultAuthentication.GetTokenAsync(address, cancellationToken);
                    return;
                case Surface.HttpClient:
                    await AuthenticateWithClient(address, cancellationToken);
                    return;
            }

            using var provider = new HashiCorpVaultSecretsProvider(SecretsProviderSpec.Parse($"hashivault+http://{endpoint}/secret"), "production");
            await provider.ResolveAsync("key", new ConfigEntry(ConfigEntryKind.Reference, "fixture"), cancellationToken);
        }
        finally
        {
            foreach (var (name, value) in previous)
            {
                Environment.SetEnvironmentVariable(name, value);
            }
        }
    }

    static async Task AuthenticateWithClient(Uri address, CancellationToken cancellationToken)
    {
        using var handler = new RecordingVault();
        using var client = new HttpClient(handler, disposeHandler: false) { BaseAddress = address };
        try
        {
#pragma warning disable CS0618 // Exercise the compatibility overload.
            await VaultAuthentication.GetTokenAsync(client, cancellationToken);
#pragma warning restore CS0618
        }
        finally
        {
            handler.Requests.Count.ShouldEqual(0);
        }
    }
}
