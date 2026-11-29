// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Web;
using Cratis.Cli.Commands.Direct;
using Cratis.Cli.Commands.Studio.given;

namespace Cratis.Cli.Commands.Studio.for_StudioTokenEndpoint;

public class when_redeeming_an_authorization_code : Specification
{
    readonly DirectChallenge _proof = DirectChallenge.Create();
    string? _verifier;

    async Task Because()
    {
        var server = new an_oauth_server(_ => an_oauth_server.Json("""{"token_type":"Bearer","access_token":"access","refresh_token":"renew","expires_in":900}"""));
        using var http = new HttpClient(server);
        await server.Endpoint(http).Redeem("code", new Uri("http://127.0.0.1:12345/callback"), _proof.Verifier, CancellationToken.None);
        _verifier = HttpUtility.ParseQueryString(server.Body)["code_verifier"];
    }

    [Fact] void should_post_the_verifier_for_the_browser_challenge() => _verifier.ShouldEqual(_proof.Verifier);
}
