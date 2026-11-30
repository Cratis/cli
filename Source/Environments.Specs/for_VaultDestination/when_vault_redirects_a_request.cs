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
    [InlineData("token", false, "GET /v1/secret/data/fixture", typeof(SecretNotAvailableException))]
    [InlineData("approle", false, "POST /v1/auth/approle/login", typeof(EnvironmentException))]
    [InlineData("kubernetes", false, "POST /v1/auth/kubernetes/login", typeof(EnvironmentException))]
    [InlineData("approle", true, "POST /v1/auth/approle/login", typeof(EnvironmentException))]
    [InlineData("kubernetes", true, "POST /v1/auth/kubernetes/login", typeof(EnvironmentException))]
    public async Task should_fail_after_one_request_without_contacting_the_redirect_target(string mode, bool authenticateDirectly, string requestLine, Type failure)
    {
        using var origin = new TcpListener(IPAddress.Loopback, 0);
        using var target = new TcpListener(IPAddress.Loopback, 0);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        origin.Start();
        target.Start();
        var request = Send(mode, origin.LocalEndpoint, authenticateDirectly, deadline.Token);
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

    static async Task Send(string mode, EndPoint endpoint, bool authenticateDirectly, CancellationToken cancellationToken)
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

            if (authenticateDirectly)
            {
                await VaultAuthentication.GetTokenAsync(new Uri($"http://{endpoint}"), cancellationToken);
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
}
