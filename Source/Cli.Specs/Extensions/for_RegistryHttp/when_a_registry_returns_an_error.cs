// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Cli.Extensions.for_RegistryHttp;

public class when_a_registry_returns_an_error
{
    [Fact]
    public async Task should_report_the_status_without_rendering_untrusted_reason_or_body()
    {
        using var server = new FakeRegistryServer
        {
            Intercept = _ => new(HttpStatusCode.BadGateway) { ReasonPhrase = "reason-sentinel", Content = new StringContent("body-sentinel") }
        };
        using var http = new HttpClient(server);
        var registry = new OciExtensionRegistry(new(http, new FixedCredentials()));

        var failure = (ExtensionFailure)await Catch.Exception(() => registry.Versions("registry.internal/cratis/extension-stripe", CancellationToken.None));

        failure.Kind.ShouldEqual(ExtensionFailureKind.Unreachable);
        failure.Message.ShouldNotContain("reason-sentinel");
        failure.Message.ShouldNotContain("body-sentinel");
    }
}
