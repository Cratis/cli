// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;

namespace Cratis.Cli.for_ChronicleSettings.when_resolving_connection_string;

[Collection(CliSpecsCollection.Name)]
public class and_a_legacy_login_has_no_token : given.a_temp_config_directory
{
    string _connection = null!;
    StringWriter _warning = null!;
    TextWriter _previousError = null!;

    void Establish()
    {
        ChronicleSettings.ResetWarningsForSpecs();
        new CliConfiguration
        {
            ActiveContext = "legacy",
            Contexts = new Dictionary<string, CliContext>
            {
                ["legacy"] = new() { Server = "chronicle://legacy:35000", LoggedInUser = "admin" }
            }
        }.Save();
        _previousError = Console.Error;
        _warning = new StringWriter();
        Console.SetError(_warning);
    }

    void Because()
    {
        var settings = new ChronicleSettings();
        _connection = settings.ResolveConnectionString();
        settings.ResolveConnectionString();
    }

    /// <inheritdoc/>
    protected override void CleanUp()
    {
        try
        {
            Console.SetError(_previousError);
            ChronicleSettings.ResetWarningsForSpecs();
        }
        finally
        {
            base.CleanUp();
        }
    }

    [Fact] void should_warn_only_once() => _warning.ToString().Split("Warning:").Length.ShouldEqual(2);
    [Fact] void should_connect_without_authentication() => new ChronicleConnectionString(_connection).AuthenticationMode.ShouldEqual(AuthenticationMode.None);
    [Fact] void should_warn_on_stderr_to_log_in_again() => _warning.ToString().ShouldContain("cratis chronicle login");
    [Fact] void should_not_include_warning_in_connection_string() => _connection.ShouldNotContain("Warning:");
}
