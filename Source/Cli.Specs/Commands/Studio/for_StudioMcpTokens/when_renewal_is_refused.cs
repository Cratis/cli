// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Cli.Commands.Studio.given;

namespace Cratis.Cli.Commands.Studio.for_StudioMcpTokens;

public class when_renewal_is_refused : Specification
{
    Exception? _refused;
    StudioMcpGrant? _remaining;
    int _exchanges;

    async Task Because()
    {
        var server = new an_oauth_server(_ => an_oauth_server.Json("""{"error":"invalid_grant","error_description":"original"}""", HttpStatusCode.BadRequest));
        using var http = new HttpClient(server);
        var grants = await an_oauth_server.Seed();
        var provider = server.Provider(http, grants);
        _refused = await Catch.Exception(() => provider.Access(null, CancellationToken.None));
        _remaining = await grants.Read(an_oauth_server.Binding, CancellationToken.None);
        await Catch.Exception(() => provider.Access(null, CancellationToken.None));
        _exchanges = server.Requests;
    }

    [Fact] void should_require_a_new_interactive_sign_in() => _refused.ShouldBeOfExactType<StudioSignInRequired>();
    [Fact] void should_point_to_sign_in() => _refused!.Message.ShouldContain("cratis build connect");
    [Fact] void should_not_disclose_the_refused_credential() => _refused!.ToString().ShouldNotContain("original");
    [Fact] void should_remove_the_unusable_grant() => _remaining.ShouldBeNull();
    [Fact] void should_not_keep_posting_a_refused_credential() => _exchanges.ShouldEqual(1);
}
