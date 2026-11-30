// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.Http.Json;
using System.Text.Json;

namespace Cratis.Environments.Secrets;

/// <summary>
/// Obtains a HashiCorp Vault client token with a token, Kubernetes or AppRole login, chosen from the standard environment variables:
/// <c language="csharp">VAULT_TOKEN</c>; <c language="csharp">VAULT_ROLE_ID</c> and <c language="csharp">VAULT_SECRET_ID</c>; or <c language="csharp">VAULT_K8S_ROLE</c> (service account token from <c language="csharp">VAULT_K8S_TOKEN_FILE</c>).
/// The trusted Vault destination selects the auth mount. For <c language="csharp">VAULT_ADDR</c>, <c language="csharp">VAULT_AUTH_MOUNT</c> overrides the auth method's default mount.
/// </summary>
public static class VaultAuthentication
{
    const string DefaultServiceAccountToken = "/var/run/secrets/kubernetes.io/serviceaccount/token";

    /// <summary>
    /// Resolves a client token.
    /// </summary>
    /// <param name="address">The trusted Vault origin.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The client token.</returns>
    /// <exception cref="EnvironmentException">Thrown when no authentication is configured or the login fails.</exception>
    public static Task<string> GetTokenAsync(Uri address, CancellationToken cancellationToken) =>
        GetTokenAsync(address, null, cancellationToken);

    /// <summary>
    /// Resolves a client token using the supplied client's base address. Authentication uses its own transport with redirects disabled.
    /// </summary>
    /// <param name="http">A client with <see cref="HttpClient.BaseAddress"/> set to the trusted Vault origin. Only its explicit Vault namespace is copied, if present; its handler is not used.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The client token.</returns>
    /// <exception cref="EnvironmentException">Thrown when the client has no base address, the explicit namespace is invalid, or authentication fails.</exception>
    [Obsolete("Use GetTokenAsync(Uri, CancellationToken) and set VAULT_NAMESPACE if needed. The supplied HttpClient transport is not used.")]
    public static Task<string> GetTokenAsync(HttpClient http, CancellationToken cancellationToken)
    {
        var address = http.BaseAddress ?? throw new EnvironmentException("The HTTP client must set BaseAddress to a trusted HashiCorp Vault origin.");
        return GetTokenAsync(address, ReadExplicitNamespace(http), cancellationToken);
    }

    internal static async Task<string> GetTokenAsync(HttpClient http, VaultDestination destination, Func<string, string?> readEnvironment, CancellationToken cancellationToken)
    {
        var token = readEnvironment("VAULT_TOKEN");
        if (!string.IsNullOrEmpty(token))
        {
            return token;
        }

        var roleId = readEnvironment("VAULT_ROLE_ID");
        if (!string.IsNullOrEmpty(roleId))
        {
            var secretId = readEnvironment("VAULT_SECRET_ID") ?? string.Empty;
            var login = new Uri(destination.Origin, $"v1/auth/{destination.AuthMount ?? "approle"}/login");
            return await LoginAsync(http, login, new { role_id = roleId, secret_id = secretId }, cancellationToken);
        }

        var role = readEnvironment("VAULT_K8S_ROLE");
        if (!string.IsNullOrEmpty(role))
        {
            var tokenFile = readEnvironment("VAULT_K8S_TOKEN_FILE") ?? DefaultServiceAccountToken;
            if (!File.Exists(tokenFile))
            {
                throw new EnvironmentException($"Kubernetes service account token file not found: {tokenFile}");
            }

            var jwt = (await File.ReadAllTextAsync(tokenFile, cancellationToken)).Trim();
            var login = new Uri(destination.Origin, $"v1/auth/{destination.AuthMount ?? "kubernetes"}/login");
            return await LoginAsync(http, login, new { role, jwt }, cancellationToken);
        }

        throw new EnvironmentException("No HashiCorp Vault authentication configured. Set VAULT_TOKEN, or VAULT_ROLE_ID and VAULT_SECRET_ID (AppRole), or VAULT_K8S_ROLE (Kubernetes).");
    }

    static async Task<string> GetTokenAsync(Uri address, string? explicitNamespace, CancellationToken cancellationToken)
    {
        var destination = VaultDestination.Require(address.OriginalString, Environment.GetEnvironmentVariable);
        using var http = destination.CreateClient();
        var vaultNamespace = explicitNamespace ?? Environment.GetEnvironmentVariable("VAULT_NAMESPACE");
        if (!string.IsNullOrEmpty(vaultNamespace))
        {
            http.DefaultRequestHeaders.Add("X-Vault-Namespace", vaultNamespace);
        }

        return await GetTokenAsync(http, destination, Environment.GetEnvironmentVariable, cancellationToken);
    }

    static string? ReadExplicitNamespace(HttpClient http)
    {
        if (!http.DefaultRequestHeaders.NonValidated.TryGetValues("X-Vault-Namespace", out var values))
        {
            return null;
        }

        if (values.Count == 1 && values.Single() is { Length: > 0 } vaultNamespace &&
            !vaultNamespace.Any(c => c is <= ' ' or >= '\x7f' or ','))
        {
            return vaultNamespace;
        }

        throw new EnvironmentException("X-Vault-Namespace must contain a single nonempty Vault namespace without whitespace or commas.");
    }

    static async Task<string> LoginAsync(HttpClient http, Uri login, object body, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync(login, body, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new EnvironmentException($"HashiCorp Vault login failed with HTTP {(int)response.StatusCode}.");
        }

        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return json.RootElement.GetProperty("auth").GetProperty("client_token").GetString()
            ?? throw new EnvironmentException("HashiCorp Vault login returned no client token.");
    }
}
