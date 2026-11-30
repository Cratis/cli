// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Cratis.Cli.Extensions;

/// <summary>
/// Sends requests to one registry host, answering its authentication challenge from the host's credential.
/// </summary>
/// <remarks>
/// A request goes out anonymously first; the credential is read (and a passphrase asked for) only when the registry challenges.
/// </remarks>
/// <param name="http">The <see cref="HttpClient"/>.</param>
/// <param name="credentials">Where credentials come from.</param>
public partial class RegistryHttp(HttpClient http, IRegistryCredentials credentials)
{
    static readonly string[] _challengeFields = ["service", "scope"];

    readonly Dictionary<string, BearerToken> _tokens = [];
    readonly Dictionary<string, RegistryCredential?> _known = [];

    [GeneratedRegex("(?<key>\\w+)=\"(?<value>[^\"]*)\"", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ChallengeParameter { get; }

    /// <summary>
    /// Sends a request; a challenge is answered once.
    /// </summary>
    /// <param name="host">The registry host, with its port when it is not the default.</param>
    /// <param name="reference">The reference as the model writes it, for messages.</param>
    /// <param name="request">Creates the request; called again after a challenge.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The response; the caller disposes it.</returns>
    /// <exception cref="ExtensionFailure">Thrown when the registry cannot be reached or refuses the credentials.</exception>
    public async Task<HttpResponseMessage> Send(string host, string reference, Func<HttpRequestMessage> request, CancellationToken cancellationToken)
    {
        ExtensionAddresses.RequireReference(reference);
        using var initial = request();
        var authority = RequireAuthority(initial.RequestUri, host, reference);
        var canAuthenticate = ExtensionAddresses.IsHttps(authority);
        var key = authority.GetLeftPart(UriPartial.Authority);
        _known.TryGetValue(key, out var credential);
        var response = await Dispatch(initial, reference, canAuthenticate ? credential : null, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized) return Check(response, () => RegistryRefused(authority, reference, credential));
        var challenge = response.Headers.WwwAuthenticate.FirstOrDefault();
        response.Dispose();
        if (challenge is null) throw RegistryRefused(authority, reference, credential);

        _tokens.Remove(key);
        credential = await Answer(authority, reference, challenge, cancellationToken);
        using var retry = request();
        if (!SameAuthority(authority, RequireAuthority(retry.RequestUri, host, reference))) throw Refused(host, reference, credential);
        var retried = await Dispatch(retry, reference, credential, cancellationToken);
        return Check(retried, () => RegistryRefused(authority, reference, credential));
    }

    internal static HttpClient CreateClient()
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, CheckCertificateRevocationList = true, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("cratis-cli");
        return client;
    }

    internal static void RequireSuccess(HttpResponseMessage response, string reference)
    {
        if (!response.IsSuccessStatusCode) throw new ExtensionFailure(ExtensionFailureKind.Unreachable, reference, $"The registry returned HTTP {(int)response.StatusCode}.");
    }

    internal static async Task<byte[]> ReadBytes(HttpResponseMessage response, string reference, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new ExtensionFailure(ExtensionFailureKind.Unreachable, reference, "Could not read the registry response.");
        }
    }

    internal static bool SameAuthority(Uri first, Uri second) => first.Scheme == second.Scheme && first.Authority.Equals(second.Authority, StringComparison.OrdinalIgnoreCase);

    internal async Task<HttpResponseMessage> DownloadAnonymously(string reference, Uri target, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, target);
        return await SendRequest(request, reference, cancellationToken);
    }

    internal async Task<byte[]> ReadDownload(HttpResponseMessage response, string reference, CancellationToken cancellationToken)
    {
        const int maxRedirects = 5;
        if (!IsRedirect(response))
        {
            RequireSuccess(response, reference);
            return await ReadBytes(response, reference, cancellationToken);
        }

        var uri = RedirectOf(response, reference);
        for (var redirect = 0; redirect < maxRedirects; redirect++)
        {
            using var redirected = await DownloadAnonymously(reference, uri, cancellationToken);
            if (!IsRedirect(redirected))
            {
                RequireSuccess(redirected, reference);
                return await ReadBytes(redirected, reference, cancellationToken);
            }

            uri = RedirectOf(redirected, reference);
        }

        throw new ExtensionFailure(ExtensionFailureKind.Unreachable, reference, "Too many redirects for the registry download.");
    }

    static bool IsRedirect(HttpResponseMessage response) => response.StatusCode is HttpStatusCode.MovedPermanently or
        HttpStatusCode.Found or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;

    static Uri RedirectOf(HttpResponseMessage response, string reference) =>
        response.RequestMessage?.RequestUri is { } source && response.Headers.Location is { } location &&
        Uri.TryCreate(source, location, out var target) && ExtensionAddresses.IsHttps(target)
            ? target : throw new ExtensionFailure(ExtensionFailureKind.Mismatched, reference, "The registry supplied an invalid download redirect.");

    static Uri RequireAuthority(Uri? target, string host, string reference) =>
        target is not null && ExtensionAddresses.IsRegistryUri(target) && Uri.TryCreate($"{target.Scheme}://{host}/", UriKind.Absolute, out var expected) && SameAuthority(expected, target)
            ? target : throw new ExtensionFailure(ExtensionFailureKind.Mismatched, reference, "The registry request does not target its configured authority.");

    static ExtensionFailure Refused(string host, string reference, RegistryCredential? credential)
    {
        var key = ConfiguredRegistryCredentials.KeyOf(host, "token");
        var message = credential is null
            ? $"{host} refused anonymous access to this package: it is private, or it does not exist. If it is private, store a credential with 'cratis config set {key} --secret'."
            : $"{host} refused the configured credential. Check {key}, or its username and password.";
        return new(ExtensionFailureKind.Unauthorized, reference, message);
    }

    static AuthenticationHeaderValue? Basic(RegistryCredential? credential)
    {
        if (credential is null || credential.Secrets.FirstOrDefault() is not { } secret) return null;
        return new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{credential.Username ?? "token"}:{credential.Password ?? secret}")));
    }

    static string TokenOf(JsonElement response)
    {
        if (response.TryGetProperty("token", out var token)) return token.GetString() ?? string.Empty;
        return response.TryGetProperty("access_token", out var access) ? access.GetString() ?? string.Empty : string.Empty;
    }

    static ExtensionFailure AnonymousRealmRefused(Uri registry, Uri realm, string reference)
    {
        var key = ConfiguredRegistryCredentials.KeyOf(registry.Authority, ConfiguredRegistryCredentials.BearerRealmAuthorityField);
        var origin = realm.GetLeftPart(UriPartial.Authority);
        return new(ExtensionFailureKind.Unauthorized, reference, $"{registry.Authority} uses a Bearer realm on another authority ({origin}), and anonymous token access did not grant registry access. If you trust that token service, set {key} to {origin} before using registry credentials.");
    }

    static bool IsAllowedRealm(Uri registry, Uri realm) => ExtensionAddresses.IsHttps(registry)
        ? ExtensionAddresses.IsHttps(realm)
        : ExtensionAddresses.IsRegistryUri(realm) && SameAuthority(registry, realm);

    static Uri? TokenEndpoint(string parameters)
    {
        var values = ChallengeParameter.Matches(parameters).GroupBy(match => match.Groups["key"].Value).ToDictionary(group => group.Key, group => group.First().Groups["value"].Value);
        if (!values.TryGetValue("realm", out var realm)) return null;
        if (!Uri.TryCreate(realm, UriKind.Absolute, out var endpoint) || !ExtensionAddresses.IsRegistryUri(endpoint)) return null;
        var query = string.Join('&', _challengeFields.Where(values.ContainsKey).Select(key => $"{key}={Uri.EscapeDataString(values[key])}"));
        return query.Length == 0 ? endpoint : new UriBuilder(endpoint) { Query = endpoint.Query.Length == 0 ? query : $"{endpoint.Query[1..]}&{query}" }.Uri;
    }

    static Uri RequireRealm(Uri registry, string reference, string challenge)
    {
        var realm = TokenEndpoint(challenge);
        if (realm is null || !IsAllowedRealm(registry, realm))
        {
            throw new ExtensionFailure(ExtensionFailureKind.Unauthorized, reference, "The registry supplied an invalid Bearer realm. Token services must use HTTPS, except on the same local HTTP registry.");
        }

        return realm;
    }

    static HttpResponseMessage Check(HttpResponseMessage response, Func<ExtensionFailure> refused)
    {
        if (response.StatusCode is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)) return response;
        response.Dispose();
        throw refused();
    }

    ExtensionFailure RegistryRefused(Uri registry, string reference, RegistryCredential? credential) =>
        _tokens.GetValueOrDefault(registry.GetLeftPart(UriPartial.Authority))?.UnapprovedRealm is { } realm
            ? AnonymousRealmRefused(registry, realm, reference) : Refused(registry.Authority, reference, credential);

    async Task<RegistryCredential?> Answer(Uri registry, string reference, AuthenticationHeaderValue challenge, CancellationToken cancellationToken)
    {
        if (challenge.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase))
        {
            return await AnswerBearer(registry, reference, challenge.Parameter ?? string.Empty, cancellationToken);
        }

        var credential = ExtensionAddresses.IsHttps(registry) ? await CredentialFor(registry, cancellationToken) : null;
        return credential ?? throw Refused(registry.Authority, reference, credential);
    }

    async Task<RegistryCredential?> AnswerBearer(Uri registry, string reference, string challenge, CancellationToken cancellationToken)
    {
        var realm = RequireRealm(registry, reference, challenge);

        var unapproved = !SameAuthority(registry, realm) && !await IsApprovedRealm(registry, realm, cancellationToken);
        var credential = !unapproved && ExtensionAddresses.IsHttps(realm) ? await CredentialFor(registry, cancellationToken) : null;
        var token = await Token(realm, reference, credential, cancellationToken);
        if (token.Length == 0)
        {
            throw unapproved ? AnonymousRealmRefused(registry, realm, reference) : Refused(registry.Authority, reference, credential);
        }

        _tokens[registry.GetLeftPart(UriPartial.Authority)] = new(token, unapproved ? realm : null);
        return credential;
    }

    Task<bool> IsApprovedRealm(Uri registry, Uri realm, CancellationToken cancellationToken) => credentials is ConfiguredRegistryCredentials configured
        ? configured.ApprovesBearerRealm(registry, realm, cancellationToken)
        : Task.FromResult(false);

    async Task<RegistryCredential?> CredentialFor(Uri registry, CancellationToken cancellationToken)
    {
        var key = registry.GetLeftPart(UriPartial.Authority);
        if (_known.TryGetValue(key, out var credential)) return credential;
        return _known[key] = await credentials.For(registry.Authority, cancellationToken);
    }

    Task<HttpResponseMessage> Dispatch(HttpRequestMessage message, string reference, RegistryCredential? credential, CancellationToken cancellationToken)
    {
        var key = message.RequestUri!.GetLeftPart(UriPartial.Authority);
        if (_tokens.TryGetValue(key, out var bearer)) message.Headers.Authorization = new("Bearer", bearer.Value);
        else message.Headers.Authorization = Basic(credential);
        return SendRequest(message, reference, cancellationToken);
    }

    async Task<HttpResponseMessage> SendRequest(HttpRequestMessage request, string reference, CancellationToken cancellationToken)
    {
        try
        {
            var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.RequestMessage ??= request;
            return response;
        }
        catch (HttpRequestException)
        {
            throw new ExtensionFailure(ExtensionFailureKind.Unreachable, reference, $"Could not reach {request.RequestUri!.Authority}.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ExtensionFailure(ExtensionFailureKind.Unreachable, reference, $"Timed out waiting for {request.RequestUri!.Authority}.");
        }
    }

    async Task<string> Token(Uri endpoint, string reference, RegistryCredential? credential, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
        request.Headers.Authorization = Basic(credential);
        using var response = await SendRequest(request, reference, cancellationToken);
        if (!response.IsSuccessStatusCode) return string.Empty;
        try
        {
            using var document = JsonDocument.Parse(await ReadBytes(response, reference, cancellationToken));
            return TokenOf(document.RootElement);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return string.Empty;
        }
    }

    sealed record BearerToken(string Value, Uri? UnapprovedRealm);
}
