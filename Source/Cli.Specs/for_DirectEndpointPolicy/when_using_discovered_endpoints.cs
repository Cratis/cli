// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Cli.Commands.Direct;
using Cratis.Cli.for_DirectCredentials.given;

namespace Cratis.Cli.for_DirectEndpointPolicy;

public class when_using_discovered_endpoints
{
    const string Issuer = a_fake_authorization_server.Issuer;
    const string IssuerOrigin = "https://identity.example";
    const string SecondOrigin = "https://tokens.example";
    static readonly Uri _issuer = new(Issuer);
    static readonly DirectTarget _target = DirectTarget.Create("https://direct.example", "team");

    [Theory]
    [InlineData("https://IDENTITY.example:443", false)]
    [InlineData(SecondOrigin, true)]
    public async Task should_sign_in_refresh_and_revoke_on_approved_origins(string tokenOrigin, bool splitHost)
    {
        using var server = new a_fake_authorization_server();
        var config = splitHost ? Approve(Issuer, SecondOrigin) : null;
        var revokeOrigin = splitHost ? SecondOrigin : IssuerOrigin;
        server.DiscoveryResponse = Metadata(tokenOrigin, revokeOrigin);
        var tokens = await SignIn(server, config);

        // Use a fresh provider and a different endpoint path to verify that the saved binding is to origins.
        var provider = server.Provider(config: config);
        server.DiscoveryResponse = Metadata(tokenOrigin, revokeOrigin, "/v2");
        await provider.RefreshAccessToken(_target, _issuer, tokens.AccessToken, CancellationToken.None);
        (await provider.Revoke(_target, CancellationToken.None)).ShouldBeTrue();

        var operations = server.TokenOperations;
        operations.Select(operation => operation.Endpoint).ShouldEqual(
            [new Uri(tokenOrigin + "/token"), new Uri(tokenOrigin + "/v2/token"), new Uri(revokeOrigin + "/v2/revoke")]);
        operations[0].Form.ShouldContain("code=example-code");
        operations[0].Form.ShouldContain("code_verifier=example-verifier");
        operations[1].Form.ShouldContain("refresh_token=new-refresh");
        operations[2].Form.ShouldContain("token=new-refresh");
    }

    [Theory]
    [InlineData(SecondOrigin, true, null, null)]
    [InlineData(SecondOrigin, false, null, null)]
    [InlineData("https://identity.example:444", true, Issuer, IssuerOrigin)]
    [InlineData(SecondOrigin, false, "https://another-issuer.example/", SecondOrigin)]
    [InlineData(SecondOrigin, true, Issuer, SecondOrigin + "/token")]
    public async Task should_refuse_sign_in_without_issuer_scoped_origin_approval(string origin, bool changeToken, string? approvedIssuer, string? approvedOrigin)
    {
        using var server = new a_fake_authorization_server();
        server.DiscoveryResponse = Metadata(changeToken ? origin : IssuerOrigin, changeToken ? IssuerOrigin : origin);
        var config = approvedIssuer is null ? null : Approve(approvedIssuer, approvedOrigin!);

        (await Catch.Exception(() => SignIn(server, config))).ShouldBeOfExactType<DirectAuthError>();
        server.TokenOperations.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public async Task should_keep_an_existing_grant_at_its_bound_origins(bool changeToken, bool refresh, bool approveSecondOrigin)
    {
        using var server = new a_fake_authorization_server();
        var tokens = await SignIn(server);
        var before = server.Stored[_target.Key];
        server.TokenOperations.Clear();
        server.DiscoveryResponse = Metadata(changeToken ? SecondOrigin : IssuerOrigin, changeToken ? IssuerOrigin : SecondOrigin);
        var provider = server.Provider(config: approveSecondOrigin ? Approve(Issuer, SecondOrigin) : null);

        var error = await Catch.Exception(() => refresh
            ? provider.RefreshAccessToken(_target, _issuer, tokens.AccessToken, CancellationToken.None)
            : provider.Revoke(_target, CancellationToken.None));

        error.ShouldBeOfExactType<DirectAuthError>();
        error.Message.ShouldContain("cratis direct login");
        server.TokenOperations.ShouldBeEmpty();
        server.Stored[_target.Key].ShouldEqual(before);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_not_send_an_unbound_credential(bool refresh)
    {
        using var server = new a_fake_authorization_server();
        var legacy = a_fake_authorization_server.Grant("legacy-access", "legacy-refresh") with { EndpointOrigins = null };
        var provider = server.Provider();
        await provider.Save(_target, legacy, CancellationToken.None);

        var error = await Catch.Exception(() => refresh
            ? provider.RefreshAccessToken(_target, _issuer, legacy.AccessToken, CancellationToken.None)
            : provider.Revoke(_target, CancellationToken.None));

        error.ShouldBeOfExactType<DirectAuthError>();
        error.Message.ShouldContain("cratis direct login");
        server.TokenOperations.ShouldBeEmpty();
    }

    [Fact]
    public async Task should_not_send_a_new_grant_to_a_changed_cleanup_origin()
    {
        using var server = new a_fake_authorization_server();
        var config = Approve(Issuer, SecondOrigin);
        var provider = server.Provider(config: config);
        var tokens = await Exchange(server, config);
        server.TokenOperations.Clear();
        server.DiscoveryResponse = Metadata(IssuerOrigin, SecondOrigin);

        var error = await Catch.Exception(() => provider.Replace(_target, tokens, provider, CancellationToken.None, () => throw new IOException("publication failed")));

        error.ShouldBeOfExactType<DirectAuthError>();
        server.TokenOperations.ShouldBeEmpty();
        server.Stored.ShouldBeEmpty();
    }

    static DirectConfiguration Approve(string issuer, string origin) => new() { IssuerEndpoints = new Dictionary<string, string[]> { [issuer] = [origin] } };

    static string Metadata(string tokenOrigin, string revokeOrigin, string prefix = "") => JsonSerializer.Serialize(new
    {
        issuer = Issuer,
        authorization_endpoint = IssuerOrigin + "/authorize",
        token_endpoint = tokenOrigin + prefix + "/token",
        revocation_endpoint = revokeOrigin + prefix + "/revoke"
    });

    static async Task<DirectTokens> SignIn(a_fake_authorization_server server, DirectConfiguration? config = null)
    {
        var tokens = await Exchange(server, config);
        await server.Provider(config: config).Save(_target, tokens, CancellationToken.None);
        return tokens;
    }

    static async Task<DirectTokens> Exchange(a_fake_authorization_server server, DirectConfiguration? config)
    {
        var endpoints = await server.Discovery(config).DiscoverIssuer(_issuer, CancellationToken.None);
        var authorization = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = "example-code",
            ["code_verifier"] = "example-verifier"
        };
        return await server.Provider(config: config).Exchange(endpoints, _target, authorization, null, CancellationToken.None);
    }
}
