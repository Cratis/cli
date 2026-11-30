// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Cli.for_AuthStatusCommand.given;

namespace Cratis.Cli.for_ChronicleDestination;

[Collection(CliSpecsCollection.Name)]
public class when_selecting_a_saved_login : an_auth_status
{
    [Theory]
    [InlineData(null, "chronicle://production:35000", false)]
    [InlineData(2, "chronicle://production:35000", false)]
    [InlineData(1, "chronicle://production:35000/?disableTls=true", false)]
    [InlineData(1, "chronicle://production:35001", false)]
    [InlineData(1, "chronicle://production:35000/?auth=none", false)]
    [InlineData(1, "chronicle://PRODUCTION/", true)]
    async Task should_use_the_token_only_when_status_reports_a_match(int? bindingVersion, string server, bool matches)
    {
        var context = _configuration.GetCurrentContext();
        context.TokenBindingVersion = bindingVersion;
        context.ClientId = "service";
        context.ClientSecret = "context-secret";
        _settings.Server = server;
        await Execute();

        var connection = new recording_connection();
        await connection.Connect(_settings);

        _status.RootElement.GetProperty("loginMatchesServer").GetBoolean().ShouldEqual(matches);
        connection.Destination.AuthenticationMode.ShouldEqual(matches ? AuthenticationMode.ApiKey : AuthenticationMode.None);
        connection.Destination.ApiKey.ShouldEqual(matches ? context.AccessToken : null);
    }
}
