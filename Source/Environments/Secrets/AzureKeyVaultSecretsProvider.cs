// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Environments.Secrets;

/// <summary>
/// Keeps secrets in Azure Key Vault; the environment file holds the secret name as a reference.
/// </summary>
/// <param name="environment">The environment name, used to keep environments apart in one vault.</param>
/// <param name="secrets">The vault access.</param>
/// <param name="prefix">An optional name prefix that replaces the default <c language="csharp">cratis</c>.</param>
/// <exception cref="EnvironmentException">Thrown when the prefix is invalid.</exception>
public class AzureKeyVaultSecretsProvider(string environment, IKeyVaultSecrets secrets, string? prefix) : ISecretsProvider
{
    readonly string? _prefix = SecretsProviderSpec.ValidateAzurePrefix(prefix);

    /// <summary>
    /// Initializes a new instance of the <see cref="AzureKeyVaultSecretsProvider"/> class with the default name prefix.
    /// </summary>
    /// <param name="environment">The environment name, used to keep environments apart in one vault.</param>
    /// <param name="secrets">The vault access.</param>
    public AzureKeyVaultSecretsProvider(string environment, IKeyVaultSecrets secrets)
        : this(environment, secrets, null)
    {
    }

    /// <summary>
    /// Builds the Key Vault secret name for a key: letters, digits and dashes only, with a hash suffix that keeps different keys apart.
    /// </summary>
    /// <param name="environment">The environment name.</param>
    /// <param name="key">The configuration key.</param>
    /// <returns>The secret name.</returns>
    public static string NameFor(string environment, string key) => NameFor(environment, key, null);

    /// <summary>
    /// Builds the Key Vault secret name for a key with an optional prefix and a hash suffix.
    /// </summary>
    /// <param name="environment">The environment name.</param>
    /// <param name="key">The configuration key.</param>
    /// <param name="prefix">An optional name prefix that replaces the default <c language="csharp">cratis</c>.</param>
    /// <returns>The secret name.</returns>
    /// <exception cref="EnvironmentException">Thrown when the prefix is invalid.</exception>
    public static string NameFor(string environment, string key, string? prefix) => BuildName(environment, key, SecretsProviderSpec.ValidateAzurePrefix(prefix));

    /// <inheritdoc/>
    public async Task<ConfigEntry> StoreAsync(string key, string value, CancellationToken cancellationToken = default)
    {
        var name = BuildName(environment, key, _prefix);
        try
        {
            await secrets.SetAsync(name, value, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new SecretNotAvailableException($"Could not store '{key}' in Azure Key Vault: {ex.GetType().Name}.", ex);
        }

        return new ConfigEntry(ConfigEntryKind.Reference, name);
    }

    /// <inheritdoc/>
    public async Task<string> ResolveAsync(string key, ConfigEntry entry, CancellationToken cancellationToken = default)
    {
        string? value;
        try
        {
            value = await secrets.GetAsync(entry.Value, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new SecretNotAvailableException($"Could not read '{key}' from Azure Key Vault: {ex.GetType().Name}.", ex);
        }

        return value ?? throw new SecretNotAvailableException($"The secret for '{key}' ({entry.Value}) does not exist in the vault.");
    }

    /// <inheritdoc/>
    public Task RemoveAsync(string key, ConfigEntry entry, CancellationToken cancellationToken = default) =>
        entry.Kind == ConfigEntryKind.Reference ? secrets.DeleteAsync(entry.Value, cancellationToken) : Task.CompletedTask;

    static string BuildName(string environment, string key, string? prefix)
    {
        var readable = string.Concat($"{prefix ?? "cratis"}-{environment}-{key}".Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-')).Trim('-');
        if (readable.Length > 100)
        {
            readable = readable[..100].TrimEnd('-');
        }

        var hashInput = prefix is null ? $"{environment}\n{key}" : $"{prefix}\n{environment}\n{key}";
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(hashInput)))[..8];
        return $"{readable}-{hash}";
    }
}
