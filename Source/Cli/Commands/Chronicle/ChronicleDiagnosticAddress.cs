// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Cratis.Chronicle.Connections;

namespace Cratis.Cli.Commands.Chronicle;

/// <summary>
/// Provides a safe display form for connection diagnostics.
/// </summary>
internal static class ChronicleDiagnosticAddress
{
    /// <summary>
    /// Displays the configured endpoints and TLS state without user information or other options.
    /// </summary>
    /// <param name="connectionString">The resolved Chronicle connection string.</param>
    /// <returns>The diagnostic address, or an opaque placeholder when it cannot be determined.</returns>
    internal static string Format(string connectionString)
    {
        var address = FormatAddress(connectionString);
        if (address is null)
        {
            return ChronicleConnectionString.HiddenConnectionString;
        }

        try
        {
            var parsed = new ChronicleConnectionString(connectionString);
            if (parsed.DisableTls)
            {
                return $"{address}?disableTls=true";
            }

            return parsed.SkipTlsValidation ? address : $"{address}?skipTlsValidation=false";
        }
        catch (Exception ex) when (ex is InvalidServerAddress or MissingServerAddress or InvalidUserInfo or ArgumentException or FormatException or OverflowException)
        {
            return ChronicleConnectionString.HiddenConnectionString;
        }
    }

    static string? FormatAddress(string connectionString)
    {
        var schemeEnd = connectionString.IndexOf("://", StringComparison.Ordinal);
        if (schemeEnd < 0 || connectionString.IndexOfAny(['#', '\\']) >= 0 || connectionString.Any(char.IsControl))
        {
            return null;
        }

        var scheme = connectionString[..schemeEnd].ToLowerInvariant();
        if (scheme is not ("chronicle" or "chronicle+srv"))
        {
            return null;
        }

        var authority = GetAuthority(connectionString[(schemeEnd + 3)..]);
        if (authority is null)
        {
            return null;
        }

        var endpoints = new List<string>();
        foreach (var target in authority.Split(',', StringSplitOptions.TrimEntries))
        {
            if (!TryGetEndpoint(scheme, target, out var endpoint))
            {
                return null;
            }

            var port = endpoint.Port < 0 ? ChronicleConnectionString.Default.ServerAddress.Port : endpoint.Port;
            endpoints.Add(string.Create(CultureInfo.InvariantCulture, $"{endpoint.Host}:{port}"));
        }

        return $"{scheme}://{string.Join(',', endpoints)}";
    }

    static string? GetAuthority(string rest)
    {
        var suffixStart = rest.AsSpan().IndexOfAny('/', '?');
        var authority = suffixStart < 0 ? rest : rest[..suffixStart];
        var suffix = suffixStart < 0 ? string.Empty : rest[suffixStart..];
        if (suffix.Contains('@') || HasNonRootPath(suffix))
        {
            return null;
        }

        // Only the authority can supply endpoints. The SDK also accepts settings from the query.
        return authority[(authority.LastIndexOf('@') + 1)..];
    }

    static bool HasNonRootPath(string suffix) => suffix.StartsWith('/') && suffix.Length > 1 && suffix[1] != '?';

    static bool TryGetEndpoint(string scheme, string target, [NotNullWhen(true)] out Uri? endpoint) =>
        Uri.TryCreate($"{scheme}://{target}", UriKind.Absolute, out endpoint) &&
        endpoint.HostNameType is not (UriHostNameType.Unknown or UriHostNameType.Basic) &&
        endpoint.Port != 0 &&
        !target.EndsWith(':');
}
