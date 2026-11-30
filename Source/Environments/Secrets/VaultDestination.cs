// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace Cratis.Environments.Secrets;

internal sealed record VaultDestination(Uri Origin, string? AuthMount)
{
    const string TrustFile = "~/.cratis/vault-trust.json";
    static readonly SearchValues<char> _invalidAuthorityCharacters = SearchValues.Create("/\\@?#%");

    public static VaultDestination Require(string address, Func<string, string?> read, string? testTrustFile = null)
    {
        if (ParseOrigin(address) is not { } origin)
        {
            throw new EnvironmentException("The HashiCorp Vault address must be an HTTP or HTTPS origin with no user information, path, query or fragment.");
        }

        if (origin.Scheme == Uri.UriSchemeHttp && (!IsLoopback(origin) || read("CRATIS_VAULT_ALLOW_HTTP") != "1"))
        {
            throw new EnvironmentException("HashiCorp Vault requires HTTPS. For local development only, set CRATIS_VAULT_ALLOW_HTTP=1 to allow loopback HTTP.");
        }

        return FindConfiguredDestination(origin, testTrustFile) ?? RequireAmbientDestination(origin, read);
    }

    public HttpClient CreateClient() => new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseProxy = Origin.Scheme != Uri.UriSchemeHttp,
        SslOptions = new() { CertificateRevocationCheckMode = X509RevocationMode.Online }
    });

    static VaultDestination? FindConfiguredDestination(Uri origin, string? path)
    {
        VaultDestination? match = null;
        foreach (var entry in ReadTrustFile(path))
        {
            var destination = ParseEntry(entry);
            if (!SameOrigin(origin, destination.Origin))
            {
                continue;
            }

            if (match is not null)
            {
                throw new EnvironmentException("Configure only one Vault trust entry per origin.");
            }

            match = destination;
        }

        return match;
    }

    static VaultDestination ParseEntry(TrustedEntry? entry) =>
        ParseOrigin(entry?.Origin) is { } origin && entry?.AuthMount is { } mount && IsAuthMount(mount)
            ? new(origin, mount)
            : throw new EnvironmentException("Each Vault trust entry needs an origin and a valid authMount.");

    static VaultDestination RequireAmbientDestination(Uri origin, Func<string, string?> read)
    {
        if (ParseOrigin(read("VAULT_ADDR")) is not { } ambient || !SameOrigin(origin, ambient))
        {
            throw new EnvironmentException($"HashiCorp Vault origin '{origin.GetLeftPart(UriPartial.Authority)}' is not trusted. Set VAULT_ADDR or add the origin and authMount to {TrustFile}.");
        }

        var mount = read("VAULT_AUTH_MOUNT");
        if (mount is not null && !IsAuthMount(mount))
        {
            throw new EnvironmentException("VAULT_AUTH_MOUNT must be a valid Vault auth mount path.");
        }

        return new(ambient, mount);
    }

    static TrustedEntry?[] ReadTrustFile(string? path)
    {
        if (path is null)
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!Path.IsPathFullyQualified(home))
            {
                return [];
            }

            path = Path.Combine(home, ".cratis", "vault-trust.json");
        }

        try
        {
            return JsonSerializer.Deserialize<TrustedEntry?[]>(File.ReadAllText(path), JsonSerializerOptions.Web)
                ?? throw new EnvironmentException("The user Vault trust file must contain a JSON array of trust entries.");
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new EnvironmentException("Could not read the user Vault trust file. Check its location and JSON format.");
        }
    }

    static Uri? ParseOrigin(string? text)
    {
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))
        {
            return null;
        }

        return HasOnlyAuthority(text, uri.Scheme.Length) ? uri : null;
    }

    static bool HasOnlyAuthority(string text, int schemeLength)
    {
        if (!text.AsSpan(schemeLength).StartsWith("://", StringComparison.Ordinal))
        {
            return false;
        }

        var authority = text.AsSpan(schemeLength + 3);
        if (authority.EndsWith("/", StringComparison.Ordinal))
        {
            authority = authority[..^1];
        }

        return authority.Length > 0 && authority.IndexOfAny(_invalidAuthorityCharacters) < 0 &&
            !text.Any(c => char.IsWhiteSpace(c) || char.IsControl(c));
    }

    static bool SameOrigin(Uri left, Uri right) => left.Scheme == right.Scheme && left.Port == right.Port &&
        string.Equals(left.IdnHost, right.IdnHost, StringComparison.OrdinalIgnoreCase);

    static bool IsLoopback(Uri origin) => IPAddress.TryParse(origin.IdnHost, out var ip) && IPAddress.IsLoopback(ip);

    static bool IsAuthMount(string mount) => mount.Split('/').All(segment =>
        segment.Length > 0 && segment is not ("." or "..") && segment.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'));

    sealed record TrustedEntry(string? Origin, string? AuthMount);
}
