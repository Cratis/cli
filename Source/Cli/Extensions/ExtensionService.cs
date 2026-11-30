// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Extensions;

namespace Cratis.Cli.Extensions;

/// <summary>
/// Restores, updates and vendors the extensions a model references. The one restore code path: <c language="csharp">cratis run</c> and the language server use it too.
/// </summary>
/// <param name="packages">Finds and checks packages.</param>
/// <param name="cache">The digest-keyed cache the compiler reads.</param>
public class ExtensionService(ExtensionPackages packages, ExtensionCache cache)
{
    /// <summary>
    /// The legacy name of the signing-key sidecar. New restores do not read or write it.
    /// </summary>
    public const string KeyFileName = "publisher.key";

    /// <summary>
    /// Fills the cache from the lock. A reference the lock does not pin yet is resolved and pinned, unless <paramref name="locked"/>.
    /// </summary>
    /// <param name="workspace">The model root.</param>
    /// <param name="locked">Whether the lock must already pin every reference; the lock is then never written.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The report.</returns>
    public async Task<ExtensionReport> Restore(ExtensionWorkspace workspace, bool locked, CancellationToken cancellationToken)
    {
        var current = workspace.Lock;
        var outcomes = new List<ExtensionOutcome>();
        foreach (var reference in workspace.References.DistinctBy(item => item.Reference))
        {
            try
            {
                ValidateReference(workspace, reference);
                var entry = current.Find(reference.Reference);
                if (entry is not null && entry.Range == reference.Range)
                {
                    outcomes.Add(Outcome(entry, await Fill(entry, cancellationToken) ? "restored" : "cached"));
                    continue;
                }

                if (locked) throw new ExtensionFailure(ExtensionFailureKind.NotLocked, reference.Reference, $"'{reference.Reference}' is not pinned for version '{reference.Range}' in {ExtensionLock.FileName}; run 'cratis extension restore' and commit the lock.");
                var package = await packages.Resolve(reference, null, cancellationToken);
                await Store(package, cancellationToken);
                entry = ExtensionPackages.EntryFor(reference, package);
                current = current.With(entry);
                outcomes.Add(Outcome(entry, "pinned"));
            }
            catch (ExtensionFailure failure)
            {
                outcomes.Add(Failed(failure));
            }
        }

        return new(outcomes, [], !locked && workspace.Save(current));
    }

    /// <summary>
    /// Moves references to the newest release within their range and reports how each contract changes.
    /// </summary>
    /// <param name="workspace">The model root.</param>
    /// <param name="system">The system to update, or <see langword="null"/> for every reference.</param>
    /// <param name="dryRun">Whether to report without writing the lock.</param>
    /// <param name="allowIncompatible">Whether to write the lock although a new contract no longer offers what the model uses.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The report.</returns>
    /// <exception cref="ExtensionFailure">Thrown when the system does not name an extension.</exception>
    public async Task<ExtensionReport> Update(ExtensionWorkspace workspace, string? system, bool dryRun, bool allowIncompatible, CancellationToken cancellationToken)
    {
        var current = workspace.Lock;
        var outcomes = new List<ExtensionOutcome>();
        var changes = new List<ExtensionChange>();
        var targets = workspace.References.Where(item => system is null || item.System == system).DistinctBy(item => item.Reference).ToArray();
        if (system is not null && targets.Length == 0) throw new ExtensionFailure(ExtensionFailureKind.Unresolvable, system, $"System '{system}' does not name an extension.");
        foreach (var reference in targets)
        {
            var old = workspace.Lock.Find(reference.Reference);
            try
            {
                ValidateReference(workspace, reference);
                ValidatePreviousPin(old);
                var package = await packages.Resolve(reference, old?.Publisher, cancellationToken);
                var entry = ExtensionPackages.EntryFor(reference, package);
                if (old is not null && old.Digest == entry.Digest)
                {
                    outcomes.Add(Outcome(entry, "unchanged"));
                    continue;
                }

                var change = ExtensionChanges.Describe(workspace, cache, old, entry, package);
                changes.Add(change);
                if (change.IncompatibleUses.Count > 0 && !allowIncompatible)
                {
                    outcomes.Add(Outcome(entry, "failed") with { Failure = ExtensionFailureKind.Incompatible, Message = $"'{reference.Reference}' {entry.Version} no longer offers what the model uses ({change.IncompatibleUses.Count} use(s)); the lock was not changed for it." });
                    continue;
                }

                if (dryRun) cache.Store(package.Digest, package.Contract);
                else await Store(package, cancellationToken);
                current = current.With(entry);
                outcomes.Add(Outcome(entry, dryRun ? "would-update" : "updated"));
            }
            catch (ExtensionFailure failure)
            {
                outcomes.Add(Failed(failure));
            }
        }

        return new(outcomes, changes, !dryRun && workspace.Save(current));
    }

    /// <summary>
    /// Copies every locked artifact to a destination.
    /// </summary>
    /// <param name="workspace">The model root.</param>
    /// <param name="destination">Where to copy to.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The report.</returns>
    public async Task<ExtensionReport> Vendor(ExtensionWorkspace workspace, IExtensionDestination destination, CancellationToken cancellationToken)
    {
        var outcomes = new List<ExtensionOutcome>();
        var refused = new HashSet<string>(StringComparer.Ordinal);
        foreach (var reference in workspace.References.DistinctBy(item => item.Reference))
        {
            try
            {
                ValidateReference(workspace, reference);
                if (workspace.Lock.Find(reference.Reference)?.Range != reference.Range)
                {
                    throw new ExtensionFailure(ExtensionFailureKind.NotLocked, reference.Reference, $"'{reference.Reference}' is not pinned for version '{reference.Range}' in {ExtensionLock.FileName}; restore first.");
                }
            }
            catch (ExtensionFailure failure)
            {
                outcomes.Add(Failed(failure));
                refused.Add(reference.Reference);
            }
        }

        foreach (var entry in workspace.Lock.Entries.Where(entry => !refused.Contains(entry.Reference)))
        {
            try
            {
                var package = await Fetch(entry, cancellationToken);
                await destination.Push(package, cancellationToken);
                outcomes.Add(Outcome(entry, "vendored"));
            }
            catch (ExtensionFailure failure)
            {
                outcomes.Add(Failed(failure));
            }
        }

        return new(outcomes, [], false);
    }

    /// <summary>
    /// Verifies each locked package and returns its signing key so Stage can verify the package it fetches itself.
    /// A package whose key the registry vouches for (npm) has none.
    /// </summary>
    /// <param name="workspace">The model root.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The base64 SubjectPublicKeyInfo keys by publisher.</returns>
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> PublisherKeys(ExtensionWorkspace workspace, CancellationToken cancellationToken)
    {
        var keys = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var entry in workspace.Lock.Entries.Where(entry => workspace.References.Any(reference => reference.Reference == entry.Reference)))
        {
            var package = await Fetch(entry, cancellationToken);
            if (package.Signature is not { Anchor: SignatureAnchor.Embedded } signature) continue;
            var key = Convert.ToBase64String(signature.PublicKey);
            if (!keys.TryGetValue(signature.Publisher, out var existing)) keys[signature.Publisher] = existing = [];
            if (!existing.Contains(key, StringComparer.Ordinal)) existing.Add(key);
        }

        return keys.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value, StringComparer.Ordinal);
    }

    internal static ExtensionFailure? RangeConflict(ExtensionReference reference, IEnumerable<ExtensionReference> references) =>
        references.Any(other => other.Reference == reference.Reference && other.Range != reference.Range)
            ? new(ExtensionFailureKind.Mismatched, reference.Reference, $"'{reference.Reference}' is requested with conflicting version ranges.") : null;

    static void ValidateReference(ExtensionWorkspace workspace, ExtensionReference reference)
    {
        ExtensionAddresses.RequireReference(reference.Reference);
        if (RangeConflict(reference, workspace.References) is { } conflict) throw conflict;
    }

    static void ValidatePreviousPin(ExtensionLockEntry? entry)
    {
        if (entry is not null) ExtensionPackages.ValidatePin(entry);
    }

    static ExtensionOutcome Outcome(ExtensionLockEntry entry, string status) => new(entry.Reference, status, entry.Version, entry.Digest, entry.Publisher);

    static ExtensionOutcome Failed(ExtensionFailure failure) => new(failure.Reference, "failed", Failure: failure.Kind, Message: failure.Message);

    async Task<bool> Fill(ExtensionLockEntry entry, CancellationToken cancellationToken)
    {
        var package = await Fetch(entry, cancellationToken);
        var cached = cache.TryRead(entry.Digest) is { } bytes && bytes.AsSpan().SequenceEqual(package.Contract);
        var hasEvidence = Evidence(entry.Digest, entry.Resolved, entry.Version).ContainsEvidence(entry.Digest);
        if (!cached || !hasEvidence) await Store(package, cancellationToken);
        return !cached || !hasEvidence;
    }

    Task<RegistryPackage> Fetch(ExtensionLockEntry entry, CancellationToken cancellationToken)
    {
        ExtensionPackages.ValidatePin(entry);
        return packages.Fetch(entry, Evidence(entry.Digest, entry.Resolved, entry.Version), cancellationToken);
    }

    async Task Store(RegistryPackage package, CancellationToken cancellationToken)
    {
        await Evidence(package.Digest, package.Resolved, package.Version).StoreEvidence(package, cancellationToken);
        cache.Store(package.Digest, package.Contract);
    }

    VendoredExtensionStore Evidence(string digest, string resolved, string version)
    {
        var release = ExtensionHashes.Of(System.Text.Encoding.UTF8.GetBytes($"{resolved}\n{version}"))[7..];
        return new(Path.Combine(Path.GetDirectoryName(cache.PathOf(digest))!, "evidence", release));
    }
}
