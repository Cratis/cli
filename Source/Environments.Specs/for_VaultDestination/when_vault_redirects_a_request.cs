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
    [InlineData("token", Surface.Provider, "GET /v1/secret/data/fixture", typeof(SecretNotAvailableException), null)]
    [InlineData("approle", Surface.Provider, "POST /v1/auth/approle/login", typeof(EnvironmentException), null)]
    [InlineData("kubernetes", Surface.Provider, "POST /v1/auth/kubernetes/login", typeof(EnvironmentException), null)]
    [InlineData("approle", Surface.Address, "POST /v1/auth/approle/login", typeof(EnvironmentException), null)]
    [InlineData("kubernetes", Surface.Address, "POST /v1/auth/kubernetes/login", typeof(EnvironmentException), null)]
    [InlineData("approle", Surface.HttpClient, "POST /v1/auth/approle/login", typeof(EnvironmentException), null)]
    [InlineData("approle", Surface.HttpClient, "POST /v1/auth/approle/login", typeof(EnvironmentException), "explicit/team/")]
    public async Task should_fail_after_one_request_without_contacting_the_redirect_target(string mode, Surface surface, string requestLine, Type failure, string? explicitNamespace)
    {
        using var origin = new TcpListener(IPAddress.Loopback, 0);
        using var target = new TcpListener(IPAddress.Loopback, 0);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        origin.Start();
        target.Start();
        var request = Send(mode, origin.LocalEndpoint, surface, explicitNamespace, deadline.Token);
        using var peer = await origin.AcceptTcpClientAsync(deadline.Token);
        await using var stream = peer.GetStream();
        using var reader = new StreamReader(stream, leaveOpen: true);
        var firstLine = await reader.ReadLineAsync(deadline.Token);
        var headers = new List<string>();
        while (await reader.ReadLineAsync(deadline.Token) is { Length: > 0 } header)
        {
            headers.Add(header);
        }
        var redirect = $"HTTP/1.1 307 Temporary Redirect\r\nLocation: http://{target.LocalEndpoint}/next\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(redirect), deadline.Token);
        var error = await Catch.Exception(async () => await request);

        (firstLine?.StartsWith(requestLine + " ", StringComparison.Ordinal) ?? false).ShouldBeTrue();
        var namespaceHeader = headers.Single(header => header.StartsWith("X-Vault-Namespace:", StringComparison.OrdinalIgnoreCase));
        namespaceHeader[(namespaceHeader.IndexOf(':') + 1)..].Trim().ShouldEqual(explicitNamespace ?? "ambient/team/");
        headers.Exists(header => header.StartsWith("X-Fixture:", StringComparison.OrdinalIgnoreCase)).ShouldBeFalse();
        origin.Pending().ShouldBeFalse();
        target.Pending().ShouldBeFalse();
        error.GetType().ShouldEqual(failure);
    }

    [Theory]
    [InlineData("one,two")]
    [InlineData(" ")]
    [InlineData("one\r\ntwo")]
    public async Task should_refuse_an_invalid_explicit_namespace_without_connecting(string value)
    {
        using var origin = new TcpListener(IPAddress.Loopback, 0);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        origin.Start();

        var error = await Catch.Exception(() => Send("approle", origin.LocalEndpoint, Surface.HttpClient, value, deadline.Token));

        error.ShouldBeOfExactType<EnvironmentException>();
        origin.Pending().ShouldBeFalse();
    }

    public enum Surface
    {
        Provider,
        Address,
        HttpClient
    }

    static async Task Send(string mode, EndPoint endpoint, Surface surface, string? explicitNamespace, CancellationToken cancellationToken)
    {
        using var setup = new VaultScenario(mode);
        setup.Variables["CRATIS_VAULT_ALLOW_HTTP"] = "1";
        setup.Variables["VAULT_ADDR"] = $"http://{endpoint}";
        setup.Variables["VAULT_NAMESPACE"] = "ambient/team/";
        var names = setup.Variables.Keys.Concat(["VAULT_TOKEN", "VAULT_ROLE_ID", "VAULT_AUTH_MOUNT"]).Distinct();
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
                    await AuthenticateWithClient(address, explicitNamespace, cancellationToken);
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

    static async Task AuthenticateWithClient(Uri address, string? explicitNamespace, CancellationToken cancellationToken)
    {
        using var handler = new RecordingVault();
        using var client = new HttpClient(handler, disposeHandler: false) { BaseAddress = address };
        client.DefaultRequestHeaders.Add("X-Fixture", "not-forwarded");
        if (explicitNamespace is not null)
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation("X-Vault-Namespace", explicitNamespace).ShouldBeTrue();
        }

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
