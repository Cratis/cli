// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;

namespace Cratis.Cli.for_LoginCommand.when_logging_in;

[Collection(CliSpecsCollection.Name)]
public class with_a_key_value_connection_string : given.a_login_command
{
    int _result;

    void Establish() => _settings.Server = "Host=production;Port=35000;SkipTlsValidation=false;CaCertificatePath=login.pem";

    async Task Because() => _result = await Execute();

    [Fact] void should_log_in_to_the_specified_endpoint() => _endpoint.RequestUri.Authority.ShouldEqual("production:35000");
    [Fact] void should_succeed() => _result.ShouldEqual(ExitCodes.Success);

    [Theory]
    [InlineData("Host=production;SkipTlsValidation=false;CaCertificatePath=login.pem", AuthenticationMode.ApiKey)]
    [InlineData("chronicle://production/?skipTlsValidation=false&caCertificatePath=login.pem", AuthenticationMode.ApiKey)]
    [InlineData("chronicle://production/?skipTlsValidation=true&caCertificatePath=login.pem", AuthenticationMode.None)]
    [InlineData("chronicle://production/?skipTlsValidation=false&caCertificatePath=other.pem", AuthenticationMode.None)]
    void should_reuse_the_login_only_with_the_same_trust_settings(string server, AuthenticationMode expected)
    {
        var selected = new ChronicleConnectionString(new ChronicleSettings { Server = server }.ResolveConnectionString());
        selected.AuthenticationMode.ShouldEqual(expected);
        selected.ApiKey.ShouldEqual(expected == AuthenticationMode.ApiKey ? "user-token" : null);
    }
}
