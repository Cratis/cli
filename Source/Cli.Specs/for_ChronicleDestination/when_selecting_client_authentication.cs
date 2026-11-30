// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;

namespace Cratis.Cli.for_ChronicleDestination;

[Collection(CliSpecsCollection.Name)]
public class when_selecting_client_authentication : given.a_temp_config_directory
{
    string? _previousEnvironment;

    void Establish()
    {
        _previousEnvironment = Environment.GetEnvironmentVariable(CliDefaults.ConnectionStringEnvVar);
        Environment.SetEnvironmentVariable(CliDefaults.ConnectionStringEnvVar, null);
        new CliConfiguration
        {
            Contexts = new Dictionary<string, CliContext>
            {
                ["default"] = new() { Server = "chronicle://production:35000", ClientId = "service", ClientSecret = "context-secret" }
            }
        }.Save();
    }

    [Theory]
    [InlineData("chronicle://other:35000", false)]
    [InlineData("chronicle://other:35000", true)]
    [InlineData("chronicle://other:35000/?apiKey=", false)]
    [InlineData("chronicle://production:35001", false)]
    [InlineData("chronicle://production:35000/?disableTls=true", false)]
    [InlineData("chronicle+srv://production:35000", false)]
    [InlineData("chronicle://production:35000,other:35000", false)]
    [InlineData("chronicle://production:35000,", false)]
    [InlineData("chronicle://production:35000/?Servers=other:35000", false)]
    async Task should_not_send_context_credentials_to_another_or_ambiguous_destination(string server, bool fromEnvironment)
    {
        if (fromEnvironment)
        {
            Environment.SetEnvironmentVariable(CliDefaults.ConnectionStringEnvVar, server);
        }

        var connection = new recording_connection();
        await connection.Connect(new ChronicleSettings { Server = fromEnvironment ? null : server });

        connection.Destination.AuthenticationMode.ShouldEqual(AuthenticationMode.None);
        connection.Destination.Password.ShouldBeNull();
    }

    [Theory]
    [InlineData("chronicle://PRODUCTION/", AuthenticationMode.ClientCredentials, "context-secret")]
    [InlineData("chronicle://explicit:fixture@other:35000", AuthenticationMode.ClientCredentials, "fixture")]
    [InlineData("chronicle://production:35000/?%61piKey=fixture", AuthenticationMode.ApiKey, null)]
    [InlineData("chronicle://production:35000/?auth=none", AuthenticationMode.None, null)]
    async Task should_keep_authentication_for_the_matching_origin_or_explicit_selection(string server, AuthenticationMode mode, string? password)
    {
        var connection = new recording_connection();
        await connection.Connect(new ChronicleSettings { Server = server });

        connection.Destination.AuthenticationMode.ShouldEqual(mode);
        connection.Destination.Password.ShouldEqual(password);
        if (mode == AuthenticationMode.ApiKey)
        {
            connection.Destination.ApiKey.ShouldEqual("fixture");
        }
    }

    protected override void CleanUp()
    {
        Environment.SetEnvironmentVariable(CliDefaults.ConnectionStringEnvVar, _previousEnvironment);
        base.CleanUp();
    }
}
