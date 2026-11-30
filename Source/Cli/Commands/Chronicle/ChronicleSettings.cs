// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Globalization;
using Cratis.Cli.Commands.Chronicle.Workbench;

namespace Cratis.Cli.Commands.Chronicle;

/// <summary>
/// Settings shared by all commands that connect to a Chronicle server.
/// </summary>
public class ChronicleSettings : GlobalSettings
{
    internal const string LoginRefreshHint = "The stored login needs to be refreshed; run 'cratis chronicle login' again.";

    static int _legacyWarningReported;
    static int _tokenMismatchReported;

    /// <summary>
    /// Gets or sets the Chronicle server connection string.
    /// </summary>
    [CommandOption("--server <CONNECTION_STRING>")]
    [Description("Chronicle server connection string (e.g. chronicle://localhost:35000)")]
    public string? Server { get; set; }

    /// <summary>
    /// Gets or sets whether the interceptor already reported an expired login.
    /// </summary>
    internal bool LoginExpiredReported { get; set; }

    /// <summary>
    /// Gets or sets whether the interceptor already reported a connection resolution error.
    /// </summary>
    internal bool ConnectionResolutionReported { get; set; }

    /// <summary>
    /// Gets a value indicating whether a legacy login needs to be renewed.
    /// </summary>
    internal bool LegacyLoginNeedsRefresh { get; private set; }

    /// <summary>
    /// Resolves the effective connection string by checking flag, environment variable, current context, then default.
    /// Stored credentials are composed in only when they match the selected destination.
    /// </summary>
    /// <returns>The resolved connection string.</returns>
    public string ResolveConnectionString() => ComposeCredentials(ResolveServer());

    /// <summary>
    /// Normalizes the server address for comparison with the issuer of a login token.
    /// </summary>
    /// <param name="connectionString">The connection string to inspect.</param>
    /// <returns>The normalized server host and port.</returns>
    internal static string GetTokenServer(ChronicleConnectionString connectionString) =>
        TokenServer.Normalize(connectionString.ServerAddress);

    /// <summary>
    /// Resets process-wide warning flags for isolated specifications.
    /// </summary>
    internal static void ResetWarningsForSpecs()
    {
        Interlocked.Exchange(ref _legacyWarningReported, 0);
        Interlocked.Exchange(ref _tokenMismatchReported, 0);
    }

    internal static bool HasSavedLogin(CliContext context) =>
        !string.IsNullOrWhiteSpace(context.LoggedInUser) || !string.IsNullOrWhiteSpace(context.AccessToken);

    internal static bool LoginMatches(string server, CliContext context) =>
        ChronicleDestination.Parse(server) is { } parsed && !RequestsNoAuthentication(server) && !HasExplicitCredentials(parsed) &&
        ChronicleDestination.Resolve(server, parsed)?.MatchesLogin(context) == true && HasUsableToken(context);

    internal static bool SelectsExplicitAuthentication(string server) =>
        ChronicleDestination.Parse(server) is { } parsed && (RequestsNoAuthentication(server) || HasExplicitCredentials(parsed));

    /// <summary>
    /// Resolves the selected server without composing context credentials (used by login).
    /// </summary>
    /// <returns>The connection string for the selected server.</returns>
    internal string ResolveServer()
    {
        string connectionString;

        if (!string.IsNullOrWhiteSpace(Server))
        {
            connectionString = Server;
        }
        else
        {
            var envVar = Environment.GetEnvironmentVariable(CliDefaults.ConnectionStringEnvVar);
            if (!string.IsNullOrWhiteSpace(envVar))
            {
                connectionString = envVar;
            }
            else
            {
                var config = CliConfiguration.Load();
                connectionString = ChronicleDestination.ContextServer(config.GetCurrentContext());
            }
        }

        return connectionString;
    }

    static bool HasUsableToken(CliContext context) =>
        !string.IsNullOrWhiteSpace(context.AccessToken) &&
        DateTimeOffset.TryParse(context.TokenExpiry, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var expiry) &&
        expiry > DateTimeOffset.UtcNow.AddMinutes(1);

    static bool HasExplicitCredentials(ChronicleConnectionString parsed) =>
        parsed.ApiKey is not null || parsed.Username is not null || parsed.Password is not null;

    static bool RequestsNoAuthentication(string connectionString)
    {
        if (!ChronicleDestination.IsUrl(connectionString))
        {
            return new ChronicleConnectionStringBuilder(connectionString).NoAuthentication;
        }

        var queryStart = connectionString.IndexOf('?');
        if (queryStart < 0)
        {
            return false;
        }

        var auth = connectionString[(queryStart + 1)..].Split('&')
            .Select(pair => pair.Split('='))
            .LastOrDefault(pair => pair.Length == 2 && string.Equals(Uri.UnescapeDataString(pair[0]), "auth", StringComparison.OrdinalIgnoreCase));
        return auth is not null && string.Equals(Uri.UnescapeDataString(auth[1]), "none", StringComparison.OrdinalIgnoreCase);
    }

    static string AppendAuthOption(string connectionString, string option) =>
        $"{connectionString}{(connectionString.Contains('?') ? "&" : "?")}{option}";

    static string WithoutAuthentication(string connectionString) =>
        ChronicleDestination.IsUrl(connectionString)
            ? AppendAuthOption(connectionString, "auth=none")
            : $"{connectionString};auth=none";

    static string WithBearer(string connectionString, string token) =>
        ChronicleDestination.IsUrl(connectionString)
            ? AppendAuthOption(connectionString, $"apiKey={Uri.EscapeDataString(token)}")
            : new DbConnectionStringBuilder { ConnectionString = connectionString, ["apiKey"] = token }.ConnectionString;

    static string InsertCredentials(string connectionString, string clientId, string clientSecret)
    {
        if (!ChronicleDestination.IsUrl(connectionString))
        {
            return new DbConnectionStringBuilder
            {
                ConnectionString = connectionString,
                ["Username"] = clientId,
                ["Password"] = clientSecret
            }.ConnectionString;
        }

        const string scheme = "chronicle://";
        var encodedId = Uri.EscapeDataString(clientId);
        var encodedSecret = Uri.EscapeDataString(clientSecret);
        return $"{scheme}{encodedId}:{encodedSecret}@{connectionString[scheme.Length..]}";
    }

    string ComposeCredentials(string connectionString)
    {
        // Leave invalid inputs and explicit authentication to the normal connection parser.
        if (ChronicleDestination.Parse(connectionString) is not { } parsed || RequestsNoAuthentication(connectionString))
        {
            return connectionString;
        }

        if (HasExplicitCredentials(parsed))
        {
            // Empty credential fields are not permission to enter the SDK's default token exchange.
            return string.IsNullOrEmpty(parsed.ApiKey) && string.IsNullOrEmpty(parsed.Username) && string.IsNullOrEmpty(parsed.Password)
                ? WithoutAuthentication(connectionString)
                : connectionString;
        }

        var ctx = CliConfiguration.Load().GetCurrentContext();
        var destination = ChronicleDestination.Resolve(connectionString, parsed);
        var matchesContext = destination is not null && destination == ChronicleDestination.Resolve(ChronicleDestination.ContextServer(ctx));
        if (HasSavedLogin(ctx))
        {
            return ComposeSavedLogin(connectionString, ctx, destination);
        }

        // Do not enter the token exchange (including the disk cache) for an unbound destination.
        if (!matchesContext)
        {
            return WithoutAuthentication(connectionString);
        }

        if (!string.IsNullOrWhiteSpace(ctx.ClientId) && !string.IsNullOrWhiteSpace(ctx.ClientSecret))
        {
            return InsertCredentials(connectionString, ctx.ClientId!, ctx.ClientSecret!);
        }

        // Chronicle only serves its token endpoint over TLS.
        return destination!.DisableTls
            ? connectionString
            : InsertCredentials(connectionString, ChronicleConnectionString.DevelopmentClient, ChronicleConnectionString.DevelopmentClientSecret);
    }

    string ComposeSavedLogin(string server, CliContext context, ChronicleDestination? destination)
    {
        if (!ChronicleDestination.HasLoginBinding(context))
        {
            LegacyLoginNeedsRefresh = true;
            if (this is not WorkbenchSettings && Interlocked.Exchange(ref _legacyWarningReported, 1) == 0)
            {
                Console.Error.WriteLine($"Warning: {LoginRefreshHint}");
            }

            return WithoutAuthentication(server);
        }

        if (destination?.MatchesLogin(context) != true)
        {
            ReportLoginMismatch(context, destination);
            return WithoutAuthentication(server);
        }

        if (HasUsableToken(context))
        {
            return WithBearer(server, context.AccessToken!);
        }

        throw new LoginSessionExpired(context.LoggedInUser ?? string.Empty);
    }

    void ReportLoginMismatch(CliContext ctx, ChronicleDestination? destination)
    {
        if (string.IsNullOrWhiteSpace(ctx.LoggedInUser) || this is WorkbenchSettings ||
            Interlocked.Exchange(ref _tokenMismatchReported, 1) != 0)
        {
            return;
        }

        var selected = destination switch
        {
            { DisableTls: true } => destination.Origin,
            { } => destination.Authority,
            _ => "the selected server"
        };

        Console.Error.WriteLine($"Note: the stored login for {ctx.LoggedInUser} belongs to {ctx.TokenServer}; this command connects to {selected} without it. Run 'cratis chronicle login {ctx.LoggedInUser}' to log in to this server.");
    }
}
