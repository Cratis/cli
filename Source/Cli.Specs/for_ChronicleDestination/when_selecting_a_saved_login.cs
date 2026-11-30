// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Cli.for_AuthStatusCommand.given;

namespace Cratis.Cli.for_ChronicleDestination;

[Collection(CliSpecsCollection.Name)]
public class when_selecting_a_saved_login : an_auth_status
{
    const string StrictServer = "chronicle://production:35000/?skipTlsValidation=false&caCertificatePath=context.pem";

    [Theory]
    [InlineData(null, StrictServer, true, false)]
    [InlineData(1, StrictServer, true, false)]
    [InlineData(2, StrictServer, false, false)]
    [InlineData(3, StrictServer, true, false)]
    [InlineData(2, StrictServer + "&disableTls=true", true, false)]
    [InlineData(2, StrictServer + "&Host=other", true, false)]
    [InlineData(2, StrictServer + "&Port=35001", true, false)]
    [InlineData(2, "chronicle://production:35001/?skipTlsValidation=false&caCertificatePath=context.pem", true, false)]
    [InlineData(2, StrictServer + "&Scheme=chronicle%2Bsrv", true, false)]
    [InlineData(2, StrictServer + "&auth=none", true, false)]
    [InlineData(2, StrictServer + "&certificatePath=other.pfx", true, false)]
    [InlineData(2, "chronicle://production/?skipTlsValidation=true&caCertificatePath=context.pem", true, false)]
    [InlineData(2, "chronicle://production/?caCertificatePath=context.pem", true, false)]
    [InlineData(2, "chronicle://production/?skipTlsValidation=false&caCertificatePath=other.pem", true, false)]
    [InlineData(2, "chronicle://PRODUCTION/?caCertificatePath=context.pem&skipTlsValidation=False", true, true)]
    async Task should_use_the_token_only_when_status_reports_a_match(int? bindingVersion, string server, bool hasTrustBinding, bool matches)
    {
        var context = _configuration.GetCurrentContext();
        context.Server = StrictServer;
        context.TokenBindingVersion = bindingVersion;
        context.TokenTlsTrustBinding = hasTrustBinding ? ChronicleDestination.Resolve(StrictServer)!.TlsTrustBinding : null;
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
