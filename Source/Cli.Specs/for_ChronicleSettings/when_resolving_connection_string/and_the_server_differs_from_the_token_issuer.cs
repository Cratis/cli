// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;

namespace Cratis.Cli.for_ChronicleSettings.when_resolving_connection_string;

[Collection(CliSpecsCollection.Name)]
public class and_the_server_differs_from_the_token_issuer : given.a_temp_config_directory
{
    string _override = null!;
    string _environment = null!;
    string? _previousEnvironment;
    StringWriter _debug = null!;
    TextWriter _previousError = null!;

    void Establish()
    {
        ChronicleSettings.ResetWarningsForSpecs();
        new CliConfiguration
        {
            ActiveContext = "production",
            Contexts = new Dictionary<string, CliContext>
            {
                ["production"] = new()
                {
                    Server = "chronicle://production:35000",
                    LoggedInUser = "admin",
                    AccessToken = "private-token",
                    TokenExpiry = DateTimeOffset.UtcNow.AddHours(1).ToString("O"),
                    TokenBindingVersion = ChronicleDestination.TlsBindingVersion,
                    TokenTlsTrustBinding = ChronicleDestination.Resolve("chronicle://localhost")!.TlsTrustBinding,
                    TokenServer = "production:35000"
                }
            }
        }.Save();
        _previousEnvironment = Environment.GetEnvironmentVariable(CliDefaults.ConnectionStringEnvVar);
        _previousError = Console.Error;
        _debug = new StringWriter();
        Console.SetError(_debug);
    }

    void Because()
    {
        _override = new ChronicleSettings { Server = "chronicle://other:35001" }.ResolveConnectionString();
        Environment.SetEnvironmentVariable(CliDefaults.ConnectionStringEnvVar, "chronicle://environment:35002");
        _environment = new ChronicleSettings().ResolveConnectionString();
    }

    /// <inheritdoc/>
    protected override void CleanUp()
    {
        try
        {
            Environment.SetEnvironmentVariable(CliDefaults.ConnectionStringEnvVar, _previousEnvironment);
            Console.SetError(_previousError);
            ChronicleSettings.ResetWarningsForSpecs();
        }
        finally
        {
            base.CleanUp();
        }
    }

    [Fact] void should_warn_about_the_mismatch_only_once() => _debug.ToString().Split("belongs to production:35000").Length.ShouldEqual(2);
    [Fact] void should_not_send_the_token_to_the_override() => _override.ShouldNotContain("private-token");
    [Fact] void should_not_send_the_token_to_the_environment_server() => _environment.ShouldNotContain("private-token");
    [Fact] void should_connect_without_authentication_for_the_override() => new ChronicleConnectionString(_override).AuthenticationMode.ShouldEqual(AuthenticationMode.None);
    [Fact] void should_explain_the_mismatch_without_debug() => _debug.ToString().ShouldContain("Note: the stored login for admin belongs to production:35000; this command connects to other:35001 without it. Run 'cratis chronicle login admin' to log in to this server.");
    [Fact] void should_not_disclose_the_token() => _debug.ToString().ShouldNotContain("private-token");
}
