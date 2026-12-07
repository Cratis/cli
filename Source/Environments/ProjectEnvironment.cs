// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Environments.Secrets;

namespace Cratis.Environments;

/// <summary>
/// An opened environment: its values, with secrets resolved through the environment's secrets provider.
/// </summary>
public class ProjectEnvironment
{
    readonly ProjectEnvironments _environments;
    readonly IPassphraseSource _passphrase;
    readonly IKeyVaultSecrets? _keyVault;
    readonly Func<SecretsProviderSpec, string, ISecretsProvider>? _vaultProvider;
    readonly List<string> _secretRemovalWarnings = [];
    ISecretsProvider? _provider;
    SecretStore? _store;
    string _revision;

    ProjectEnvironment(
        ProjectEnvironments environments,
        string name,
        (EnvironmentDocument Document, string Revision) saved,
        IPassphraseSource passphrase,
        IKeyVaultSecrets? keyVault,
        Func<SecretsProviderSpec, string, ISecretsProvider>? vaultProvider)
    {
        _environments = environments;
        Name = name;
        (Document, _revision) = saved;
        _passphrase = passphrase;
        _keyVault = keyVault;
        _vaultProvider = vaultProvider;
        SecretRemovalWarnings = _secretRemovalWarnings.AsReadOnly();
    }

    /// <summary>
    /// Gets the environment name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the underlying document.
    /// </summary>
    public EnvironmentDocument Document { get; private set; }

    /// <summary>
    /// Gets the configuration keys, sorted.
    /// </summary>
    public IReadOnlyList<string> Keys => [.. Document.Config.Keys];

    /// <summary>
    /// Gets the secrets provider specification.
    /// </summary>
    public SecretsProviderSpec Provider => SecretsProviderSpec.Parse(Document.SecretsProvider);

    /// <summary>
    /// Gets the number of successful removal requests for previous vault entries in the last change.
    /// </summary>
    public int SecretsRemoved { get; private set; }

    /// <summary>
    /// Gets warnings for previous vault entries retained or pending cleanup.
    /// </summary>
    public IReadOnlyList<string> SecretRemovalWarnings { get; }

    /// <summary>
    /// Creates a new environment file with the given secrets provider.
    /// </summary>
    /// <param name="environments">The project environments.</param>
    /// <param name="name">The environment name.</param>
    /// <param name="providerSpec">The secrets provider specification, defaulting to the passphrase provider.</param>
    /// <param name="passphrase">The passphrase source; asked for a new passphrase only by the passphrase provider.</param>
    /// <param name="kdf">Ignored. New environments are always written with the current default key derivation cost.</param>
    /// <param name="keyVault">Optional Key Vault access.</param>
    /// <param name="vaultHandler">Ignored. HashiCorp Vault requests use the provider's own transport with redirects disabled.</param>
    /// <returns>The new, saved environment.</returns>
    /// <exception cref="EnvironmentException">Thrown when the environment already exists.</exception>
    public static ProjectEnvironment Create(
        ProjectEnvironments environments,
        string name,
        string? providerSpec,
        IPassphraseSource passphrase,
        KdfParameters? kdf = null,
        IKeyVaultSecrets? keyVault = null,
        HttpMessageHandler? vaultHandler = null) =>
        CreateWithVaultProvider(environments, name, providerSpec, passphrase, null, kdf, keyVault);

    /// <summary>
    /// Opens an existing environment.
    /// </summary>
    /// <param name="environments">The project environments.</param>
    /// <param name="name">The environment name.</param>
    /// <param name="passphrase">The passphrase source.</param>
    /// <param name="keyVault">Optional Key Vault access, defaulting to <see cref="AzureKeyVaultSecrets"/>.</param>
    /// <param name="vaultHandler">Ignored. HashiCorp Vault requests use the provider's own transport with redirects disabled.</param>
    /// <returns>The environment.</returns>
    /// <exception cref="EnvironmentNotFoundException">Thrown when the environment does not exist.</exception>
    public static ProjectEnvironment Open(
        ProjectEnvironments environments,
        string name,
        IPassphraseSource passphrase,
        IKeyVaultSecrets? keyVault = null,
        HttpMessageHandler? vaultHandler = null)
    {
        var saved = environments.Read(name) ?? throw new EnvironmentNotFoundException(name);
        return new(environments, name, saved, passphrase, keyVault, null);
    }

    /// <summary>
    /// Gets the entry stored for a key, without resolving it.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The entry, or null.</returns>
    public ConfigEntry? GetEntry(string key) => Document.Config.GetValueOrDefault(key);

    /// <summary>
    /// Resolves the value of a key, decrypting or fetching secrets.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The value, or null when the key is not set.</returns>
    public async Task<string?> GetValueAsync(string key, CancellationToken cancellationToken = default)
    {
        var entry = GetEntry(key);
        if (entry is null)
        {
            return null;
        }

        return entry.Kind == ConfigEntryKind.Plain ? entry.Value : await Provider_().ResolveAsync(key, entry, cancellationToken);
    }

    /// <summary>
    /// Resolves every value, including secrets.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The values by key.</returns>
    public async Task<IReadOnlyDictionary<string, string>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        Dictionary<string, string> result = [with(StringComparer.Ordinal)];
        foreach (var key in Keys)
        {
            result[key] = (await GetValueAsync(key, cancellationToken))!;
        }

        return result;
    }

    /// <summary>
    /// Sets a value and saves the file. A secret goes through the secrets provider and only its protected form is written.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <param name="secret">True to protect the value with the secrets provider.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task.</returns>
    public Task SetAsync(string key, string value, bool secret, CancellationToken cancellationToken = default) =>
        MutateAsync(journal => SetCoreAsync(journal, key, value, secret, cancellationToken), cancellationToken);

    /// <summary>
    /// Removes a key and any secret material stored for it, then saves the file.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True when the key existed.</returns>
    public Task<bool> RemoveAsync(string key, CancellationToken cancellationToken = default) =>
        MutateAsync(journal => RemoveCoreAsync(journal, key, cancellationToken), cancellationToken);

    /// <summary>
    /// Moves every secret to another secrets provider and removes previous material when safe. No clear text is written.
    /// </summary>
    /// <param name="providerSpec">The new provider specification.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The number of secrets moved.</returns>
    public Task<int> ChangeSecretsProviderAsync(string providerSpec, CancellationToken cancellationToken = default) =>
        MutateAsync(journal => ChangeSecretsProviderCoreAsync(journal, providerSpec, cancellationToken), cancellationToken);

    /// <summary>
    /// Re-encrypts every secret under a new passphrase and a new salt.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The number of secrets re-encrypted.</returns>
    /// <exception cref="EnvironmentException">Thrown when the environment does not use the passphrase provider.</exception>
    public Task<int> ChangePassphraseAsync(CancellationToken cancellationToken = default) =>
        MutateAsync(journal => ChangePassphraseCoreAsync(journal, cancellationToken), cancellationToken);

    internal static ProjectEnvironment CreateWithVaultProvider(
        ProjectEnvironments environments,
        string name,
        string? providerSpec,
        IPassphraseSource passphrase,
        Func<SecretsProviderSpec, string, ISecretsProvider>? vaultProvider,
        KdfParameters? kdf,
        IKeyVaultSecrets? keyVault)
    {
        using var held = EnvironmentLock.Acquire(environments.StateDirectory);
        if (environments.Exists(name))
        {
            throw new EnvironmentException($"Environment '{name}' already exists.");
        }

        var spec = SecretsProviderSpec.Parse(providerSpec);
        var document = new EnvironmentDocument { SecretsProvider = spec.Text };
        if (spec.Kind == SecretsProviderKind.Passphrase)
        {
            PassphraseSecretsProvider.Initialize(document, passphrase.GetNewPassphrase(), kdf);
        }

        var revision = environments.Save(name, document, expectedRevision: null);
        return new(environments, name, (document, revision), passphrase, keyVault, vaultProvider);
    }

    static void ValidateKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Any(char.IsControl))
        {
            throw new EnvironmentException("A configuration key must not be empty or contain control characters.");
        }
    }

    static (string Provider, string? Salt, string? Check, KdfParameters? Kdf) SecretsSettings(EnvironmentDocument document) =>
        (document.SecretsProvider, document.EncryptionSalt, document.EncryptionCheck, document.Kdf);

    static bool SameReference(ConfigEntry? candidate, ConfigEntry entry) =>
        candidate is { Kind: ConfigEntryKind.Reference } && string.Equals(candidate.Value, entry.Value, StringComparison.OrdinalIgnoreCase);

    async Task<T> MutateAsync<T>(Func<SecretCleanupJournal, Task<T>> mutate, CancellationToken cancellationToken)
    {
        using var held = EnvironmentLock.Acquire(_environments.StateDirectory);
        SecretsRemoved = 0;
        _secretRemovalWarnings.Clear();
        var journal = new SecretCleanupJournal(_environments);
        await journal.ResumeAsync(CreateCleanupProvider, _secretRemovalWarnings.Add, cancellationToken);
        Refresh();
        return await mutate(journal);
    }

    void Refresh()
    {
        if (_environments.Read(Name) is not { } fresh)
        {
            throw new EnvironmentException(ProjectEnvironments.ChangedMessage(Name));
        }

        if (string.Equals(fresh.Revision, _revision, StringComparison.Ordinal))
        {
            return;
        }

        if (SecretsSettings(fresh.Document) != SecretsSettings(Document))
        {
            throw new EnvironmentException(ProjectEnvironments.ChangedMessage(Name));
        }

        (_provider as IDisposable)?.Dispose();
        _provider = null;
        _store = null;
        (Document, _revision) = fresh;
    }

    async Task<bool> SetCoreAsync(SecretCleanupJournal journal, string key, string value, bool secret, CancellationToken cancellationToken)
    {
        ValidateKey(key);
        var previous = GetEntry(key);
        var entry = secret ? await Provider_().StoreAsync(key, value, cancellationToken) : ConfigEntry.Plain(value);
        await SaveEntryAsync(journal, key, entry, previous, cancellationToken);
        return true;
    }

    async Task<bool> RemoveCoreAsync(SecretCleanupJournal journal, string key, CancellationToken cancellationToken)
    {
        if (GetEntry(key) is not { } previous)
        {
            return false;
        }

        await SaveEntryAsync(journal, key, null, previous, cancellationToken);
        return true;
    }

    async Task SaveEntryAsync(SecretCleanupJournal journal, string key, ConfigEntry? entry, ConfigEntry? previous, CancellationToken cancellationToken)
    {
        if (previous is { Kind: ConfigEntryKind.Reference } && !SameReference(entry, previous) && !IsReferencedByAnotherKey(key, previous))
        {
            journal.Schedule(Name, _store ?? SecretStore.From(Provider), [(key, previous)]);
        }

        SetEntry(key, entry);
        try
        {
            _revision = _environments.Save(Name, Document, _revision);
        }
        catch
        {
            SetEntry(key, previous);
            throw;
        }

        SecretsRemoved = await journal.CompleteAsync(Provider_, _secretRemovalWarnings.Add, cancellationToken);
    }

    void SetEntry(string key, ConfigEntry? entry)
    {
        if (entry is null)
        {
            Document.Config.Remove(key);
        }
        else
        {
            Document.Config[key] = entry;
        }
    }

    bool IsReferencedByAnotherKey(string key, ConfigEntry entry) =>
        Document.Config.Any(other => !string.Equals(other.Key, key, StringComparison.Ordinal) && SameReference(other.Value, entry));

    ISecretsProvider CreateCleanupProvider(string environment, SecretsProviderSpec spec) =>
        SecretsProviders.CreateWithVaultProvider(environment, spec, new EnvironmentDocument { SecretsProvider = spec.Text }, _passphrase, _keyVault, _vaultProvider);

    async Task<int> ChangeSecretsProviderCoreAsync(SecretCleanupJournal journal, string providerSpec, CancellationToken cancellationToken)
    {
        var spec = SecretsProviderSpec.Parse(providerSpec);
        if (spec.Kind == SecretsProviderKind.Passphrase && Provider.Kind == SecretsProviderKind.Passphrase)
        {
            return await ChangePassphraseCoreAsync(journal, cancellationToken);
        }

        var target = new EnvironmentDocument { SecretsProvider = spec.Text };
        var targetPassphrase = _passphrase;
        if (spec.Kind == SecretsProviderKind.Passphrase)
        {
            var newPassphrase = _passphrase.GetNewPassphrase();
            PassphraseSecretsProvider.Initialize(target, newPassphrase);
            targetPassphrase = PassphraseSources.Fixed(newPassphrase);
        }

        return await MoveAsync(journal, target, targetPassphrase, cancellationToken, providerSpec);
    }

    async Task<int> ChangePassphraseCoreAsync(SecretCleanupJournal journal, CancellationToken cancellationToken)
    {
        if (Provider.Kind != SecretsProviderKind.Passphrase)
        {
            throw new EnvironmentException("Only environments using the passphrase secrets provider have a passphrase.");
        }

        if (Provider_() is PassphraseSecretsProvider current)
        {
            current.VerifyPassphrase();
        }

        var newPassphrase = _passphrase.GetNewPassphrase();
        var target = new EnvironmentDocument { SecretsProvider = EnvironmentDocument.PassphraseProvider };
        PassphraseSecretsProvider.Initialize(target, newPassphrase);
        return await MoveAsync(journal, target, PassphraseSources.Fixed(newPassphrase), cancellationToken);
    }

    ISecretsProvider Provider_()
    {
        if (_provider is not null)
        {
            return _provider;
        }

        _store = SecretStore.From(Provider);
        return _provider = SecretsProviders.CreateWithVaultProvider(Name, Provider, Document, _passphrase, _keyVault, _vaultProvider);
    }

    async Task<int> MoveAsync(SecretCleanupJournal journal, EnvironmentDocument target, IPassphraseSource targetPassphrase, CancellationToken cancellationToken, string? specification = null)
    {
        var current = Provider_();
        var previousStore = _store!;
        var targetSpec = SecretsProviderSpec.Parse(target.SecretsProvider);
        var nextStore = SecretStore.From(targetSpec, specification);
        var next = SecretsProviders.CreateWithVaultProvider(Name, targetSpec, target, targetPassphrase, _keyVault, _vaultProvider);
        var moved = await CopySecretsAsync(current, next, target, cancellationToken);
        journal.Schedule(Name, previousStore, PlanCleanup(target, previousStore, nextStore));
        _revision = _environments.Save(Name, target, _revision);
        Document = target;
        _provider = next;
        _store = nextStore;
        SecretsRemoved = await journal.CompleteAsync(() => current, _secretRemovalWarnings.Add, cancellationToken);
        return moved;
    }

    async Task<int> CopySecretsAsync(ISecretsProvider current, ISecretsProvider next, EnvironmentDocument target, CancellationToken cancellationToken)
    {
        var moved = 0;
        foreach (var (key, entry) in Document.Config)
        {
            if (!entry.IsSecret)
            {
                target.Config[key] = entry;
                continue;
            }

            var value = await current.ResolveAsync(key, entry, cancellationToken);
            target.Config[key] = await next.StoreAsync(key, value, cancellationToken);
            moved++;
        }

        return moved;
    }

    List<(string Key, ConfigEntry Reference)> PlanCleanup(EnvironmentDocument target, SecretStore previous, SecretStore next)
    {
        var removals = new List<(string Key, ConfigEntry Reference)>();
        foreach (var (key, entry) in Document.Config.Where(pair => pair.Value.Kind == ConfigEntryKind.Reference))
        {
            if (previous.CanRemove(entry, target.Config.Values, next))
            {
                removals.Add((key, entry));
            }
            else if (previous.KeptWarning(key, entry, next) is { } warning)
            {
                _secretRemovalWarnings.Add(warning);
            }
        }

        return removals;
    }
}
