// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Environments.Secrets;

namespace Cratis.Environments;

internal sealed class SecretCleanupJournal
{
    internal const string FileName = "environments.cleanup.json";
    const int Version = 1;

    readonly ProjectEnvironments _environments;
    readonly string _path;
    readonly string _project;
    readonly List<Entry> _pending;
    Entry[] _scheduled = [];

    internal SecretCleanupJournal(ProjectEnvironments environments)
    {
        _environments = environments;
        _path = Path.Combine(environments.StateDirectory, FileName);
        _project = Path.TrimEndingDirectorySeparator(environments.ProjectRoot);
        _pending = Read();
    }

    internal void Schedule(string environment, SecretStore store, IReadOnlyList<(string Key, ConfigEntry Reference)> removals)
    {
        // Only vault references can enter the journal, never plain values or passphrase ciphertext.
        _scheduled = [.. removals.Where(item => item.Reference.Kind == ConfigEntryKind.Reference && store.Kind != SecretsProviderKind.Passphrase)
            .Select(item => new Entry(environment, store.Specification, item.Key, item.Reference.Value, store.Namespace)).Distinct()];
        if (_scheduled.Length == 0)
        {
            return;
        }

        _pending.AddRange(_scheduled.Except(_pending));
        Write();
    }

    internal async Task<int> CompleteAsync(Func<ISecretsProvider> provider, Action<string> warn, CancellationToken cancellationToken)
    {
        var removed = 0;
        foreach (var entry in _scheduled)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await TryRemoveAsync(entry, () => provider().RemoveAsync(entry.Key, Reference(entry), cancellationToken), warn, cancellationToken))
            {
                _pending.Remove(entry);
                removed++;
            }
        }

        if (removed > 0)
        {
            Write();
        }

        return removed;
    }

    internal async Task ResumeAsync(Func<string, SecretsProviderSpec, ISecretsProvider> createProvider, Action<string> warn, CancellationToken cancellationToken)
    {
        var retained = new List<Entry>();
        foreach (var entry in _pending)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!await ResumeEntryAsync(entry, createProvider, warn, cancellationToken))
            {
                retained.Add(entry);
            }
        }

        if (retained.Count != _pending.Count)
        {
            _pending.Clear();
            _pending.AddRange(retained);
            Write();
        }
    }

    static ConfigEntry Reference(Entry entry) => new(ConfigEntryKind.Reference, entry.Reference);

    static bool Valid(Entry? entry) => entry is not null &&
        EnvironmentName.IsValid(entry.Environment) && entry.Key is not null && entry.Reference is not null && entry.Namespace is not null &&
        SecretsProviderSpec.Parse(entry.Provider).Kind != SecretsProviderKind.Passphrase;

    static async Task RemoveWithProviderAsync(Entry entry, ISecretsProvider provider, CancellationToken cancellationToken)
    {
        using var owned = provider as IDisposable;
        await provider.RemoveAsync(entry.Key, Reference(entry), cancellationToken);
    }

    async Task<bool> ResumeEntryAsync(Entry entry, Func<string, SecretsProviderSpec, ISecretsProvider> createProvider, Action<string> warn, CancellationToken cancellationToken)
    {
        var spec = SecretsProviderSpec.Parse(entry.Provider);
        var store = SecretStore.From(spec);
        var previous = store with { Namespace = entry.Namespace };
        EnvironmentDocument? current;
        try
        {
            current = _environments.Read(entry.Environment)?.Document;
        }
        catch (EnvironmentException)
        {
            warn($"Could not read the configuration for environment '{entry.Environment}'. Its secret cleanup remains pending.");
            return false;
        }

        var target = current is null ? previous : SecretStore.From(SecretsProviderSpec.Parse(current.SecretsProvider));
        IEnumerable<ConfigEntry> live = current is null ? [] : current.Config.Values;
        if (!previous.CanRemove(Reference(entry), live, target))
        {
            if (previous.Endpoint != target.Endpoint && previous.KeptWarning(entry.Key, Reference(entry), target) is { } warning)
            {
                warn(warning);
            }

            return true;
        }

        if (spec.Kind == SecretsProviderKind.HashiCorpVault && !string.Equals(store.Namespace, entry.Namespace, StringComparison.Ordinal))
        {
            warn($"Pending cleanup for key '{entry.Key}' of environment '{entry.Environment}' uses Vault namespace '{entry.Namespace}'. Set VAULT_NAMESPACE={entry.Namespace} to finish.");
            return false;
        }

        return await TryRemoveAsync(entry, () => RemoveWithProviderAsync(entry, createProvider(entry.Environment, spec), cancellationToken), warn, cancellationToken);
    }

    async Task<bool> TryRemoveAsync(Entry entry, Func<Task> remove, Action<string> warn, CancellationToken cancellationToken)
    {
        try
        {
            await remove();
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            var kind = SecretsProviderSpec.Parse(entry.Provider).Kind;
            warn($"Could not remove the previous {kind} entry '{entry.Reference}' for key '{entry.Key}' ({exception.GetType().Name}). It will be retried on the next change to this project's environments; pending cleanup is recorded in {_path}.");
            return false;
        }
    }

    List<Entry> Read()
    {
        try
        {
            using var stream = File.OpenRead(_path);
            var journal = JsonSerializer.Deserialize<Journal>(stream, JsonSerializerOptions.Web);
            if (journal is { Version: Version, Pending: not null } &&
                string.Equals(journal.Project, _project, StringComparison.Ordinal) && journal.Pending.TrueForAll(Valid))
            {
                return journal.Pending;
            }
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return [];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or EnvironmentException)
        {
            throw ReadFailure();
        }

        throw ReadFailure();
    }

    EnvironmentException ReadFailure() => new($"Could not read pending secret cleanup at {_path}. Delete it to abandon the cleanup, then run again.");

    void Write()
    {
        if (_pending.Count == 0)
        {
            File.Delete(_path);
            return;
        }

        var directory = _environments.StateDirectory;
        EnvironmentStateDirectory.EnsureCreated(directory);
        var temporary = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
        var options = new FileStreamOptions { Access = FileAccess.Write, Mode = FileMode.CreateNew, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        var created = false;
        try
        {
            using (var stream = new FileStream(temporary, options))
            {
                created = true;
                JsonSerializer.Serialize(stream, new Journal(Version, _project, _pending), JsonSerializerOptions.Web);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, _path, overwrite: true);
        }
        catch
        {
            if (created)
            {
                File.Delete(temporary);
            }

            throw;
        }
    }

    sealed record Journal(int Version, string Project, List<Entry> Pending);
    sealed record Entry(string Environment, string Provider, string Key, string Reference, string Namespace);
}
