// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Chronicle;

/// <summary>
/// Identifies a single, direct Chronicle origin and its OAuth endpoint.
/// </summary>
/// <param name="Server">The canonical server address.</param>
/// <param name="DisableTls">Whether the Chronicle connection disables TLS.</param>
internal sealed record ChronicleDestination(ChronicleServerAddress Server, bool DisableTls)
{
    internal const string DefaultServer = "chronicle://localhost:35000";
    internal const int TlsBindingVersion = 1;

    internal string Authority => TokenServer.Normalize(Server);
    internal string Origin => $"{(DisableTls ? "http" : "https")}://{Authority}";
    internal string TokenEndpoint => $"https://{Authority}/connect/token";

    internal static string ContextServer(CliContext context) =>
        string.IsNullOrWhiteSpace(context.Server) ? DefaultServer : context.Server;

    internal static bool HasLoginBinding(CliContext context) =>
        context.TokenBindingVersion == TlsBindingVersion && !string.IsNullOrWhiteSpace(context.TokenServer);

    internal static ChronicleConnectionString? Parse(string server)
    {
        try
        {
            return new ChronicleConnectionString(server);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidServerAddress or MissingServerAddress or InvalidUserInfo or OverflowException)
        {
            return null;
        }
    }

    internal static ChronicleDestination? Resolve(string server) =>
        Parse(server) is { } parsed ? Resolve(server, parsed) : null;

    internal static ChronicleDestination? Resolve(string server, ChronicleConnectionString parsed)
    {
        if (!server.StartsWith("chronicle://", StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(server, UriKind.Absolute, out var uri) || uri.Fragment.Length > 0 ||
            Get(parsed) is not { } destination)
        {
            return null;
        }

        // The URL authority and the addresses used by the SDK must agree. Query settings can also set Host, Port or Servers.
        var declared = CanonicalServer(new(uri.Host, uri.Port < 0 ? ChronicleConnectionString.Default.ServerAddress.Port : uri.Port));
        return destination.Server == declared ? destination : null;
    }

    internal static ChronicleDestination? Get(ChronicleConnectionString connectionString)
    {
        try
        {
            if (!connectionString.IsSrv && connectionString.ServerAddresses is { Count: 1 } addresses &&
                CanonicalServer(connectionString.ServerAddress) is { } server && server == CanonicalServer(addresses[0]))
            {
                return new(server, connectionString.DisableTls);
            }
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidServerAddress or MissingServerAddress or OverflowException)
        {
            // An unbindable selection cannot authorize implicit authentication or persisted cache reuse.
        }

        return null;
    }

    internal bool MatchesLogin(CliContext context) =>
        !DisableTls && HasLoginBinding(context) && string.Equals(Authority, context.TokenServer, StringComparison.OrdinalIgnoreCase);

    static ChronicleServerAddress? CanonicalServer(ChronicleServerAddress address)
    {
        var authority = TokenServer.Normalize(address);
        if (address.Host.Contains('%') || Uri.CheckHostName(address.Host) == UriHostNameType.Unknown ||
            !Uri.TryCreate($"https://{authority}/connect/token", UriKind.Absolute, out var endpoint) ||
            !IsTokenEndpoint(endpoint) || endpoint.Port != address.Port)
        {
            return null;
        }

        return new(endpoint.Host, endpoint.Port);
    }

    static bool IsTokenEndpoint(Uri endpoint) => endpoint is
    {
        HostNameType: not UriHostNameType.Unknown,
        Port: > 0,
        UserInfo.Length: 0,
        Query.Length: 0,
        Fragment.Length: 0
    } && string.Equals(endpoint.AbsolutePath, "/connect/token", StringComparison.Ordinal);
}
