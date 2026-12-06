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
    const string DirectScheme = "chronicle";
    const string SrvScheme = "chronicle+srv";

    static readonly HashSet<string> _authorityKeys =
    [
        with(StringComparer.OrdinalIgnoreCase),
        nameof(ChronicleConnectionStringBuilder.Host),
        nameof(ChronicleConnectionStringBuilder.Port),
        "Servers",
        nameof(ChronicleConnectionStringBuilder.Scheme),
        nameof(ChronicleConnectionStringBuilder.Username),
        nameof(ChronicleConnectionStringBuilder.Password)
    ];

    /// <summary>
    /// Displays the configured endpoints and TLS state without user information or other options.
    /// </summary>
    /// <param name="connectionString">The resolved Chronicle connection string.</param>
    /// <returns>The diagnostic address, or an opaque placeholder when it cannot be determined.</returns>
    internal static string Format(string connectionString)
    {
        var authority = ParseAuthority(connectionString);
        if (authority is null)
        {
            return ChronicleConnectionString.HiddenConnectionString;
        }

        try
        {
            var parsed = new ChronicleConnectionString(connectionString);
            return FormatAddress(parsed, authority) ?? ChronicleConnectionString.HiddenConnectionString;
        }
        catch (Exception ex) when (ex is InvalidServerAddress or MissingServerAddress or InvalidUserInfo or ArgumentException or FormatException or OverflowException)
        {
            return ChronicleConnectionString.HiddenConnectionString;
        }
    }

    /// <summary>
    /// Displays a saved login binding, which is stored as a host and port, without any other content.
    /// </summary>
    /// <param name="binding">The saved binding, or a connection string.</param>
    /// <returns>The host and port, or an opaque placeholder when it cannot be determined.</returns>
    internal static string FormatBinding(string binding)
    {
        if (binding.Contains("://", StringComparison.Ordinal))
        {
            return Format(binding);
        }

        if (binding.IndexOfAny(['/', '?', '@', ',']) >= 0)
        {
            return ChronicleConnectionString.HiddenConnectionString;
        }

        var portStart = binding.LastIndexOf(':');
        if (portStart <= 0 || portStart == binding.Length - 1 || !binding[(portStart + 1)..].All(char.IsAsciiDigit))
        {
            return ChronicleConnectionString.HiddenConnectionString;
        }

        var address = Format($"{DirectScheme}://{binding}");
        var prefix = $"{DirectScheme}://";
        var optionsStart = address.IndexOf('?');
        return address.StartsWith(prefix, StringComparison.Ordinal)
            ? address[prefix.Length..(optionsStart < 0 ? address.Length : optionsStart)]
            : ChronicleConnectionString.HiddenConnectionString;
    }

    static Authority? ParseAuthority(string connectionString)
    {
        var schemeEnd = connectionString.IndexOf("://", StringComparison.Ordinal);
        if (schemeEnd < 0 || HasUnsafeCharacters(connectionString))
        {
            return null;
        }

        var scheme = connectionString[..schemeEnd].ToLowerInvariant();
        if (scheme is not (DirectScheme or SrvScheme))
        {
            return null;
        }

        var rest = connectionString[(schemeEnd + 3)..];
        var suffixStart = rest.AsSpan().IndexOfAny('/', '?');
        if (suffixStart >= 0 && !IsSafeSuffix(rest[suffixStart..]))
        {
            return null;
        }

        var authority = suffixStart < 0 ? rest : rest[..suffixStart];
        var targets = authority[(authority.LastIndexOf('@') + 1)..].Split(',', StringSplitOptions.TrimEntries);
        return new Authority(scheme, targets);
    }

    static string? FormatAddress(ChronicleConnectionString parsed, Authority authority)
    {
        var scheme = parsed.IsSrv ? SrvScheme : DirectScheme;
        var servers = parsed.ServerAddresses;
        if (scheme != authority.Scheme || authority.Targets.Length != servers.Count)
        {
            return null;
        }

        var endpoints = authority.Targets.Zip(servers, FormatEndpoint).ToArray();
        if (endpoints.Any(endpoint => endpoint is null))
        {
            return null;
        }

        return $"{scheme}://{string.Join(',', endpoints)}{FormatTlsOptions(parsed)}";
    }

    static string? FormatEndpoint(string target, ChronicleServerAddress server)
    {
        if (!TryGetEndpoint(target, out var endpoint))
        {
            return null;
        }

        var port = endpoint.Port < 0 ? ChronicleConnectionString.Default.ServerAddress.Port : endpoint.Port;

        // Compare the IPv6 literal before URI canonicalization.
        var isIpv6 = endpoint.HostNameType == UriHostNameType.IPv6;
        var authorityHost = isIpv6 ? target.Split(']', 2)[0].TrimStart('[') : endpoint.Host;
        var host = server.Host.Trim('[', ']');
        if (port != server.Port || !string.Equals(host, authorityHost, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var displayHost = isIpv6 ? endpoint.Host : host.ToLowerInvariant();
        return string.Create(CultureInfo.InvariantCulture, $"{displayHost}:{server.Port}");
    }

    static string FormatTlsOptions(ChronicleConnectionString parsed)
    {
        // The CLI reads both settings, but certificate validation does not apply without TLS.
        var skipTlsValidation = parsed.SkipTlsValidation;
        if (parsed.DisableTls)
        {
            return "?disableTls=true";
        }

        return skipTlsValidation ? string.Empty : "?skipTlsValidation=false";
    }

    static bool HasUnsafeCharacters(string connectionString) =>
        connectionString.IndexOfAny(['#', '\\']) >= 0 || connectionString.Any(char.IsControl);

    static bool IsSafeSuffix(string suffix) =>
        !suffix.Contains('@') && !HasNonRootPath(suffix) && !HasAuthorityOption(suffix);

    static bool HasNonRootPath(string suffix) => suffix.StartsWith('/') && suffix.Length > 1 && suffix[1] != '?';

    static bool HasAuthorityOption(string suffix)
    {
        // The SDK applies query options after the authority. Do not display values that could come from either source.
        var queryStart = suffix.IndexOf('?');
        return queryStart >= 0 && suffix[(queryStart + 1)..].Split('&').Any(IsAuthorityOption);
    }

    static bool IsAuthorityOption(string option)
    {
        var keyEnd = option.IndexOf('=');
        var key = keyEnd < 0 ? option : option[..keyEnd];
        return _authorityKeys.Contains(Uri.UnescapeDataString(key));
    }

    static bool TryGetEndpoint(string target, [NotNullWhen(true)] out Uri? endpoint) =>
        Uri.TryCreate($"{DirectScheme}://{target}", UriKind.Absolute, out endpoint) &&
        endpoint.HostNameType is not (UriHostNameType.Unknown or UriHostNameType.Basic) &&
        endpoint.Port != 0 &&
        !target.EndsWith(':') &&
        !target.Contains('%');

    sealed record Authority(string Scheme, string[] Targets);
}
