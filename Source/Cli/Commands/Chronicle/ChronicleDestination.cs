// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text.Json;

namespace Cratis.Cli.Commands.Chronicle;

/// <summary>
/// Identifies a single, direct Chronicle origin and its OAuth endpoint.
/// </summary>
/// <param name="Server">The canonical server address.</param>
/// <param name="DisableTls">Whether the Chronicle connection disables TLS.</param>
/// <param name="TlsTrustBinding">The fingerprint of the selected TLS trust settings.</param>
internal sealed record ChronicleDestination(ChronicleServerAddress Server, bool DisableTls, string TlsTrustBinding)
{
    internal const string DefaultServer = "chronicle://localhost:35000";
    internal const int TlsBindingVersion = 2;

    internal string Authority => TokenServer.Normalize(Server);
    internal string Origin => $"{(DisableTls ? "http" : "https")}://{Authority}";
    internal string TokenEndpoint => $"https://{Authority}/connect/token";

    internal static string ContextServer(CliContext context) =>
        string.IsNullOrWhiteSpace(context.Server) ? DefaultServer : context.Server;

    internal static bool HasLoginBinding(CliContext context) =>
        context.TokenBindingVersion == TlsBindingVersion &&
        !string.IsNullOrWhiteSpace(context.TokenServer) && !string.IsNullOrWhiteSpace(context.TokenTlsTrustBinding);

    internal static bool IsUrl(string server) =>
        server.StartsWith("chronicle://", StringComparison.OrdinalIgnoreCase) ||
        server.StartsWith("chronicle+srv://", StringComparison.OrdinalIgnoreCase);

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
        var builder = new ChronicleConnectionStringBuilder(server);
        if (!string.Equals(builder.Scheme, "chronicle", StringComparison.OrdinalIgnoreCase) || Get(parsed) is not { } destination)
        {
            return null;
        }

        if (!IsUrl(server))
        {
            // A key/value selection must name its host explicitly, not rely on the SDK's localhost default.
            return builder.ContainsKey("Host") ? destination : null;
        }

        // The URL authority and the addresses used by the SDK must agree. Query settings can also set Host, Port or Servers.
        return server.StartsWith("chronicle://", StringComparison.OrdinalIgnoreCase) && MatchesDeclaredAuthority(server, destination.Server)
            ? destination
            : null;
    }

    internal static ChronicleDestination? Get(ChronicleConnectionString connectionString)
    {
        try
        {
            if (!connectionString.IsSrv && connectionString.ServerAddresses is { Count: 1 } addresses &&
                CanonicalServer(connectionString.ServerAddress) is { } server && server == CanonicalServer(addresses[0]))
            {
                return new(server, connectionString.DisableTls, GetTlsTrustBinding(connectionString));
            }
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidServerAddress or MissingServerAddress or OverflowException)
        {
            // An unbindable selection cannot authorize implicit authentication or persisted cache reuse.
        }

        return null;
    }

    internal bool MatchesLogin(CliContext context) =>
        !DisableTls && HasLoginBinding(context) &&
        string.Equals(Authority, context.TokenServer, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(TlsTrustBinding, context.TokenTlsTrustBinding, StringComparison.Ordinal);

    static bool MatchesDeclaredAuthority(string server, ChronicleServerAddress effectiveAddress)
    {
        if (!Uri.TryCreate(server, UriKind.Absolute, out var uri) || uri.Fragment.Length > 0)
        {
            return false;
        }

        var declared = CanonicalServer(new(uri.Host, uri.Port < 0 ? ChronicleConnectionString.Default.ServerAddress.Port : uri.Port));
        return effectiveAddress == declared;
    }

    static string GetTlsTrustBinding(ChronicleConnectionString connectionString)
    {
        var settings = new[]
        {
            connectionString.SkipTlsValidation ? "skip" : "validate",
            string.IsNullOrEmpty(connectionString.CaCertificatePath) ? null : connectionString.CaCertificatePath,
            string.IsNullOrEmpty(connectionString.CertificatePath) ? null : connectionString.CertificatePath,
            IsRelative(connectionString.CaCertificatePath) || IsRelative(connectionString.CertificatePath) ? Directory.GetCurrentDirectory() : null
        };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(settings)));
    }

    static bool IsRelative(string? path) => !string.IsNullOrEmpty(path) && !Path.IsPathFullyQualified(path);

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
