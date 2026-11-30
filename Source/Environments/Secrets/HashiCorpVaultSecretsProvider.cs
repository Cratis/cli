// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Cratis.Environments.Secrets;

/// <summary>
/// Keeps secrets in a HashiCorp Vault KV v2 mount over its HTTP API; the environment file holds the secret path as a reference.
/// </summary>
public sealed class HashiCorpVaultSecretsProvider : ISecretsProvider, IDisposable
{
    const string ValueField = "value";

    readonly HttpClient _http;
    readonly VaultDestination _destination;
    readonly Func<string, string?> _readEnvironment;
    readonly string _mount;
    readonly string _prefix;
    readonly string _environment;
    string? _token;

    /// <summary>
    /// Initializes a new instance of the <see cref="HashiCorpVaultSecretsProvider"/> class.
    /// </summary>
    /// <param name="spec">The parsed <c language="csharp">hashivault://</c> specification.</param>
    /// <param name="environment">The environment name, used in the secret path.</param>
    public HashiCorpVaultSecretsProvider(SecretsProviderSpec spec, string environment)
        : this(spec, environment, null, Environment.GetEnvironmentVariable)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="HashiCorpVaultSecretsProvider"/> class using its own transport.
    /// </summary>
    /// <param name="spec">The Vault provider specification.</param>
    /// <param name="environment">The environment name.</param>
    /// <param name="handler">Ignored. Vault requests always use the provider's own transport with redirects disabled.</param>
    [Obsolete("Use HashiCorpVaultSecretsProvider(SecretsProviderSpec, string). The supplied handler is ignored.")]
    public HashiCorpVaultSecretsProvider(SecretsProviderSpec spec, string environment, HttpMessageHandler? handler = null)
        : this(spec, environment)
    {
    }

    internal HashiCorpVaultSecretsProvider(SecretsProviderSpec spec, string environment, HttpMessageHandler? handler, Func<string, string?> readEnvironment, string? testTrustFile = null)
    {
        var parts = spec.Target.Split('/', 2);
        if (parts.Length < 2)
        {
            throw new EnvironmentException("A HashiCorp Vault provider needs an address and a KV v2 mount.");
        }

        var segments = TrimLeadingSlash(parts[1]).Split('/', 2);
        _mount = Uri.EscapeDataString(ValidateSegment(segments[0]));
        _prefix = segments.Length == 1 || segments[1].Length == 0 ? "cratis" : ValidatePath(TrimEdgeSlash(segments[1]));
        _environment = ValidateSegment(environment);
        var scheme = spec.Text.StartsWith("hashivault+http://", StringComparison.OrdinalIgnoreCase) ? "http" : "https";
        _readEnvironment = readEnvironment;
        _destination = VaultDestination.Require($"{scheme}://{parts[0]}", readEnvironment, testTrustFile);
        _http = handler is null ? _destination.CreateClient() : new HttpClient(handler, disposeHandler: false);
        var ns = readEnvironment("VAULT_NAMESPACE");
        if (!string.IsNullOrEmpty(ns))
        {
            _http.DefaultRequestHeaders.Add("X-Vault-Namespace", ns);
        }
    }

    /// <summary>
    /// Builds the logical secret path for a key.
    /// </summary>
    /// <param name="key">The configuration key.</param>
    /// <returns>The path below the mount.</returns>
    public string PathFor(string key) => $"{_prefix}/{_environment}/{ValidatePath(key)}";

    /// <inheritdoc/>
    public async Task<ConfigEntry> StoreAsync(string key, string value, CancellationToken cancellationToken = default)
    {
        var path = PathFor(key);
        using var request = await CreateAsync(HttpMethod.Put, "data", path, cancellationToken);
        request.Content = JsonContent.Create(new { data = new Dictionary<string, string> { [ValueField] = value } });
        using var response = await _http.SendAsync(request, cancellationToken);
        Ensure(response, $"store '{key}'");
        return new ConfigEntry(ConfigEntryKind.Reference, path);
    }

    /// <inheritdoc/>
    public async Task<string> ResolveAsync(string key, ConfigEntry entry, CancellationToken cancellationToken = default)
    {
        ValidatePath(key);
        using var request = await CreateAsync(HttpMethod.Get, "data", entry.Value, cancellationToken);
        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new SecretNotAvailableException($"The secret for '{key}' ({entry.Value}) does not exist in Vault.");
        }

        Ensure(response, $"read '{key}'");
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return json.RootElement.GetProperty("data").GetProperty("data").GetProperty(ValueField).GetString()
            ?? throw new SecretNotAvailableException($"The secret for '{key}' has no value in Vault.");
    }

    /// <inheritdoc/>
    public async Task RemoveAsync(string key, ConfigEntry entry, CancellationToken cancellationToken = default)
    {
        if (entry.Kind != ConfigEntryKind.Reference)
        {
            return;
        }

        ValidatePath(key);
        using var request = await CreateAsync(HttpMethod.Delete, "metadata", entry.Value, cancellationToken);
        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.NotFound)
        {
            Ensure(response, $"remove '{key}'");
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _http.Dispose();

    static string TrimLeadingSlash(string path) => path.StartsWith('/') ? path[1..] : path;

    static string TrimEdgeSlash(string path) => TrimLeadingSlash(path.EndsWith('/') ? path[..^1] : path);

    static string ValidatePath(string path)
    {
        foreach (var segment in path.Split('/'))
        {
            ValidateSegment(segment);
        }

        return path;
    }

    static string ValidateSegment(string segment) =>
        segment.Length == 0 || string.Equals(segment, ".", StringComparison.Ordinal) || string.Equals(segment, "..", StringComparison.Ordinal) ||
        segment.Any(c => c is '/' or '?' or '#' or '%' or '\\' || char.IsControl(c))
            ? throw new EnvironmentException("HashiCorp Vault KV paths must contain only nonempty segments without dot traversal or reserved path characters.")
            : segment;

    static void Ensure(HttpResponseMessage response, string action)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new SecretNotAvailableException($"HashiCorp Vault could not {action}: HTTP {(int)response.StatusCode}.");
        }
    }

    async Task<HttpRequestMessage> CreateAsync(HttpMethod method, string endpoint, string path, CancellationToken cancellationToken)
    {
        var root = $"/v1/{_mount}/{endpoint}/";
        var escaped = string.Join('/', ValidatePath(path).Split('/').Select(Uri.EscapeDataString));
        var uri = new Uri(_destination.Origin, root + escaped);
        if (!uri.AbsolutePath.StartsWith(root, StringComparison.Ordinal))
        {
            throw new EnvironmentException("The HashiCorp Vault request must stay within the configured KV mount.");
        }

        _token ??= await VaultAuthentication.GetTokenAsync(_http, _destination, _readEnvironment, cancellationToken);
        var request = new HttpRequestMessage(method, uri);
        request.Headers.Add("X-Vault-Token", _token);
        return request;
    }
}
