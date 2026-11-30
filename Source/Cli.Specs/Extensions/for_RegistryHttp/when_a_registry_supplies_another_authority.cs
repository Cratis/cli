// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text;

namespace Cratis.Cli.Extensions.for_RegistryHttp;

public class when_a_registry_supplies_another_authority
{
    const string Reference = "registry.internal/cratis/extension-stripe";

    const string Realm = "https://tokens.example.invalid/token";
    const string Version = "2.3.1";
    const string ApprovalKey = "extensions.registry.registry.internal.bearer-realm-authority";

    [Theory]
    [InlineData(Realm)]
    [InlineData("https://registry.internal:444/token")]
    public async Task should_pull_with_an_anonymous_token_from_another_https_authority(string realm)
    {
        using var server = ServePackageThrough(realm);
        using var http = new HttpClient(server);
        var credentials = new FixedCredentials(new("ci", "test-sentinel", null));
        var registry = new OciExtensionRegistry(new(http, credentials));

        var package = await registry.Pull(Reference, Version, CancellationToken.None);

        package!.Version.ShouldEqual(Version);
        server.Requests[1].ShouldEqual("/token");
        server.Authorizations.Take(2).ShouldEqual([null, null]);
        Assert.All(server.Authorizations.Skip(2), value => value.ShouldEqual("Bearer issued-token"));
        credentials.Asked.ShouldEqual(0);
    }

    [Fact]
    public async Task should_read_the_registrys_credential_for_an_explicitly_approved_realm()
    {
        using var server = ServePackageThrough(Realm);
        using var http = new HttpClient(server);
        var requestedKeys = new List<string>();
        var credentials = new ConfiguredRegistryCredentials((key, _) =>
        {
            requestedKeys.Add(key);
            return Task.FromResult(key switch
            {
                ApprovalKey => "https://tokens.example.invalid",
                "extensions.registry.registry.internal.username" => "ci",
                "extensions.registry.registry.internal.password" => "test-sentinel",
                _ => null
            });
        });
        var registry = new OciExtensionRegistry(new(http, credentials));

        var package = await registry.Pull(Reference, Version, CancellationToken.None);

        package!.Version.ShouldEqual(Version);
        var expected = Convert.ToBase64String(Encoding.UTF8.GetBytes("ci:test-sentinel"));
        server.Authorizations.Take(2).ShouldEqual([null, $"Basic {expected}"]);
        Assert.All(server.Authorizations.Skip(2), value => value.ShouldEqual("Bearer issued-token"));
        requestedKeys.ShouldEqual([ApprovalKey, "extensions.registry.registry.internal.username", "extensions.registry.registry.internal.password", "extensions.registry.registry.internal.token"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_explain_how_to_approve_a_realm_when_anonymous_access_fails(bool issueToken)
    {
        using var server = ServePackageThrough(Realm, issueToken, acceptToken: false);
        using var http = new HttpClient(server);
        var requestedKeys = new List<string>();
        var credentials = new ConfiguredRegistryCredentials((key, _) =>
        {
            requestedKeys.Add(key);
            return Task.FromResult<string?>("https://tokens.example.invalid:444");
        });
        var registry = new OciExtensionRegistry(new(http, credentials));

        var failure = (ExtensionFailure)await Catch.Exception(() => registry.Pull(Reference, Version, CancellationToken.None));

        failure.Kind.ShouldEqual(ExtensionFailureKind.Unauthorized);
        failure.Message.ShouldContain("another authority");
        failure.Message.ShouldContain(ApprovalKey);
        failure.Message.ShouldContain("https://tokens.example.invalid");
        failure.Message.ShouldNotContain("private, or it does not exist");
        server.Authorizations.Take(2).ShouldEqual([null, null]);
        requestedKeys.ShouldEqual([ApprovalKey]);
    }

    [Theory]
    [InlineData("http://registry.internal/token")]
    [InlineData("http://localhost:5555/token")]
    public async Task should_not_contact_an_http_realm_from_an_https_registry(string realm)
    {
        using var server = new FakeRegistryServer { Intercept = _ => Challenge($"Bearer realm=\"{realm}\"") };
        using var http = new HttpClient(server);
        var credentials = new FixedCredentials(new("ci", "test-sentinel", null));
        var registry = new OciExtensionRegistry(new(http, credentials));

        var failure = (ExtensionFailure)await Catch.Exception(() => registry.Pull(Reference, Version, CancellationToken.None));

        failure.Kind.ShouldEqual(ExtensionFailureKind.Unauthorized);
        server.Authorizations.Single().ShouldBeNull();
        credentials.Asked.ShouldEqual(0);
    }

    [Fact]
    public async Task should_allow_anonymous_tokens_on_the_same_local_http_registry()
    {
        using var server = ServePackageThrough("http://localhost:5555/token");
        using var http = new HttpClient(server);
        var credentials = new FixedCredentials(new("ci", "test-sentinel", null));
        var registry = new OciExtensionRegistry(new(http, credentials));

        var package = await registry.Pull($"localhost:5555/{OciArtifact.Repository}", Version, CancellationToken.None);

        package!.Version.ShouldEqual(Version);
        server.Authorizations.Take(2).ShouldEqual([null, null]);
        credentials.Asked.ShouldEqual(0);
    }

    [Theory]
    [InlineData("localhost.evil.com", "https")]
    [InlineData("localhost", "http")]
    public async Task should_only_use_http_for_a_local_registry(string host, string scheme)
    {
        using var server = new FakeRegistryServer
        {
            Intercept = request =>
            {
                request.RequestUri!.Scheme.ShouldEqual(scheme);
                return null;
            }
        };
        OciArtifact.ListTags(server, Version);
        using var http = new HttpClient(server);
        var registry = new OciExtensionRegistry(new(http, new FixedCredentials()));

        var versions = await registry.Versions($"{host}/{OciArtifact.Repository}", CancellationToken.None);

        versions.Single().ShouldEqual(Version);
    }

    [Fact]
    public async Task should_only_send_authenticated_uploads_to_the_destination_authority()
    {
        using var server = new FakeRegistryServer
        {
            Intercept = request =>
            {
                if (request.Headers.Authorization is null) return Challenge("Basic realm=\"packages\"");
                if (request.Method == HttpMethod.Get) return null;
                return new(HttpStatusCode.Accepted) { Headers = { Location = new("https://uploads.example.invalid/upload") } };
            }
        };
        using var http = new HttpClient(server);
        var credentials = new FixedCredentials(new("ci", "test-sentinel", null));
        var registry = new OciExtensionRegistry(new(http, credentials), hostOverride: "registry.internal");
        var package = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);

        var failure = (ExtensionFailure)await Catch.Exception(() => registry.Push(package, CancellationToken.None));

        failure.Kind.ShouldEqual(ExtensionFailureKind.Mismatched);
        server.Requests.TrueForAll(path => path.StartsWith("/v2/", StringComparison.Ordinal)).ShouldBeTrue();
        server.Served($"/v2/{OciArtifact.Repository}/blobs/uploads/").ShouldBeTrue();
        server.Authorizations[^1].ShouldNotBeNull();
        credentials.Asked.ShouldEqual(1);
    }

    [Fact]
    public async Task should_not_read_cdn_credentials_for_an_npm_tarball()
    {
        using var server = new FakeRegistryServer { Intercept = request => request.RequestUri!.Host == "cdn.example.invalid" ? Challenge("Basic realm=\"assets\"") : null };
        server.Serve("/charts", """{"versions":{"1.2.0":{"dist":{"tarball":"https://cdn.example.invalid/charts.tgz"}}}}""");
        using var http = new HttpClient(server);
        var credentials = new FixedCredentials(new("ci", "test-sentinel", null));
        var registry = new NpmExtensionRegistry(new(http, credentials));

        (await Catch.Exception(() => registry.Pull("npm:charts", "1.2.0", CancellationToken.None))).ShouldBeOfExactType<ExtensionFailure>();

        server.Requests.ShouldEqual(["/charts", "/charts.tgz"]);
        server.Authorizations.TrueForAll(value => value is null).ShouldBeTrue();
        credentials.Asked.ShouldEqual(0);
    }

    [Fact]
    public async Task should_download_redirected_artifact_bytes_without_authentication()
    {
        using var server = new FakeRegistryServer
        {
            Intercept = request =>
            {
                if (request.RequestUri!.Host != "registry.internal") return new(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) };
                return request.Headers.Authorization is null
                    ? Challenge("Basic realm=\"packages\"")
                    : new(HttpStatusCode.TemporaryRedirect) { Headers = { Location = new("https://cdn.example.invalid/blob") } };
            }
        };
        using var http = new HttpClient(server);
        var registry = new RegistryHttp(http, new FixedCredentials(new("ci", "test-sentinel", null)));
        using var response = await registry.Send("registry.internal", Reference, () => new(HttpMethod.Get, "https://registry.internal/v2/charts/blobs/digest"), CancellationToken.None);

        (await registry.ReadDownload(response, Reference, CancellationToken.None)).ShouldEqual([1, 2, 3]);

        server.Authorizations[1].ShouldNotBeNull();
        server.Authorizations[2].ShouldBeNull();
    }

    static FakeRegistryServer ServePackageThrough(string realm, bool issueToken = true, bool acceptToken = true)
    {
        var server = new FakeRegistryServer
        {
            Intercept = request =>
            {
                if (request.RequestUri!.AbsolutePath == "/token")
                {
                    request.RequestUri.ShouldEqual(new Uri(realm));
                    return issueToken ? null : new(HttpStatusCode.Forbidden);
                }

                return acceptToken && request.Headers.Authorization?.ToString() == "Bearer issued-token"
                    ? null : Challenge($"Bearer realm=\"{realm}\"");
            }
        };
        server.Serve("/token", """{"token":"issued-token"}""");
        OciArtifact.Publish(server, Version, ExtensionContracts.Stripe2, publisher: null);
        return server;
    }

    static HttpResponseMessage Challenge(string challenge)
    {
        var response = new HttpResponseMessage(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ParseAdd(challenge);
        return response;
    }
}
