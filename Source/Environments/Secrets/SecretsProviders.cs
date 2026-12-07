// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.Secrets;

/// <summary>
/// Creates the secrets provider an environment names.
/// </summary>
public static class SecretsProviders
{
    /// <summary>
    /// Creates the provider of an environment document.
    /// </summary>
    /// <param name="environment">The environment name.</param>
    /// <param name="document">The environment document.</param>
    /// <param name="passphrase">The passphrase source, used by the passphrase provider.</param>
    /// <param name="keyVault">Optional Key Vault access, defaulting to <see cref="AzureKeyVaultSecrets"/>.</param>
    /// <param name="vaultHandler">Ignored. HashiCorp Vault requests use the provider's own transport with redirects disabled.</param>
    /// <returns>The provider.</returns>
    public static ISecretsProvider Create(
        string environment,
        EnvironmentDocument document,
        IPassphraseSource passphrase,
        IKeyVaultSecrets? keyVault = null,
        HttpMessageHandler? vaultHandler = null) =>
        Create(environment, SecretsProviderSpec.Parse(document.SecretsProvider), document, passphrase, keyVault);

    /// <summary>
    /// Creates the provider for a specification.
    /// </summary>
    /// <param name="environment">The environment name.</param>
    /// <param name="spec">The provider specification.</param>
    /// <param name="document">The environment document, which carries the passphrase provider's salt.</param>
    /// <param name="passphrase">The passphrase source, used by the passphrase provider.</param>
    /// <param name="keyVault">Optional Key Vault access, defaulting to <see cref="AzureKeyVaultSecrets"/>.</param>
    /// <param name="vaultHandler">Ignored. HashiCorp Vault requests use the provider's own transport with redirects disabled.</param>
    /// <returns>The provider.</returns>
    /// <exception cref="EnvironmentException">Thrown when the provider kind is not supported.</exception>
    public static ISecretsProvider Create(
        string environment,
        SecretsProviderSpec spec,
        EnvironmentDocument document,
        IPassphraseSource passphrase,
        IKeyVaultSecrets? keyVault = null,
        HttpMessageHandler? vaultHandler = null) =>
        CreateWithVaultProvider(environment, spec, document, passphrase, keyVault, null);

    internal static ISecretsProvider CreateWithVaultProvider(
        string environment,
        SecretsProviderSpec spec,
        EnvironmentDocument document,
        IPassphraseSource passphrase,
        IKeyVaultSecrets? keyVault,
        Func<SecretsProviderSpec, string, ISecretsProvider>? vaultProvider) =>
        spec.Kind switch
        {
            SecretsProviderKind.Passphrase => new PassphraseSecretsProvider(document, passphrase),
            SecretsProviderKind.AzureKeyVault => CreateAzureProvider(environment, spec, keyVault),
            SecretsProviderKind.HashiCorpVault => vaultProvider?.Invoke(spec, environment) ?? new HashiCorpVaultSecretsProvider(spec, environment),
            _ => throw new EnvironmentException($"Unsupported secrets provider '{spec.Text}'.")
        };

    static AzureKeyVaultSecretsProvider CreateAzureProvider(string environment, SecretsProviderSpec spec, IKeyVaultSecrets? keyVault)
    {
        var (vault, prefix) = SecretsProviderSpec.ParseAzureTarget(spec.Target);
        return new(environment, keyVault ?? new AzureKeyVaultSecrets(vault), prefix);
    }
}
