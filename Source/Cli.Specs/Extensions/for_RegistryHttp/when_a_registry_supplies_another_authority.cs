// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Cli.Extensions.for_RegistryHttp;

public class when_a_registry_supplies_another_authority
{
    const string Reference = "registry.internal/cratis/extension-stripe";

    [Theory]
    [InlineData("https://tokens.example.invalid/token")]
    [InlineData("https://registry.internal:444/token")]
    [InlineData("http://registry.internal/token")]
    public async Task should_not_open_credentials_or_contact_an_unapproved_realm(string realm)
    {
        using var server = new FakeRegistryServer { Intercept = _ => Challenge($"Bearer realm=\"{realm}\"") };
        using var http = new HttpClient(server);
        var credentials = new FixedCredentials(new("ci", "test-sentinel", null));
        var registry = new OciExtensionRegistry(new(http, credentials));

        var failure = (ExtensionFailure)await Catch.Exception(() => registry.Versions(Reference, CancellationToken.None));

        failure.Kind.ShouldEqual(ExtensionFailureKind.Unauthorized);
        server.Authorizations.Single().ShouldBeNull();
        credentials.Asked.ShouldEqual(0);
    }

    [Fact]
    public async Task should_only_send_authenticated_uploads_to_the_destination_authority()
    {
        using var server = new FakeRegistryServer
        {
            Intercept = request =>
            {
                if (request.Headers.Authorization is null) return Challenge("Basic realm=\"packages\"");
                return new(HttpStatusCode.Accepted) { Headers = { Location = new("https://uploads.example.invalid/upload") } };
            }
        };
        using var http = new HttpClient(server);
        var credentials = new FixedCredentials(new("ci", "test-sentinel", null));
        var registry = new OciExtensionRegistry(new(http, credentials), hostOverride: "registry.internal");
        var package = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);

        var failure = (ExtensionFailure)await Catch.Exception(() => registry.Push(package, CancellationToken.None));

        failure.Kind.ShouldEqual(ExtensionFailureKind.Mismatched);
        server.Requests.Count.ShouldEqual(2);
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

    static HttpResponseMessage Challenge(string challenge)
    {
        var response = new HttpResponseMessage(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ParseAdd(challenge);
        return response;
    }
}
