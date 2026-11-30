// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Extensions;

namespace Cratis.Cli.Extensions;

/// <summary>
/// Finds and checks the packages a model's references and a lock's entries name.
/// </summary>
/// <param name="origin">Where packages are published.</param>
/// <param name="source">A registry or folder to use instead of the origin, or <see langword="null"/>.</param>
/// <param name="vendored">The packages vendored beside the lock.</param>
/// <param name="trust">The trust checks.</param>
public class ExtensionPackages(IExtensionRegistry origin, IExtensionRegistry? source, VendoredExtensionStore vendored, ExtensionTrust trust)
{
    ExtensionTrust Trust => trust;

    /// <summary>
    /// Creates the lock entry that pins a package.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <param name="package">The package.</param>
    /// <returns>The entry.</returns>
    public static ExtensionLockEntry EntryFor(ExtensionReference reference, RegistryPackage package) =>
        new(reference.Reference, reference.Range, package.Resolved, package.Version, package.Digest, ExtensionHashes.Of(package.Contract), package.Signature!.Publisher);

    /// <summary>
    /// Resolves a reference to the newest release in its range, and checks it is trusted.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <param name="lockedPublisher">The publisher the lock records for it, if any.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The package.</returns>
    /// <exception cref="ExtensionFailure">Thrown when no release satisfies the range or the package may not be used.</exception>
    public Task<RegistryPackage> Resolve(ExtensionReference reference, string? lockedPublisher, CancellationToken cancellationToken) =>
        Named(reference.Reference, () => ResolveCore(reference, lockedPublisher, cancellationToken));

    /// <summary>
    /// Fetches exactly what a lock entry pins and checks it is still that and still trusted.
    /// </summary>
    /// <param name="entry">The lock entry.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The package.</returns>
    /// <exception cref="ExtensionFailure">Thrown when the package is missing, differs from the lock or may not be used.</exception>
    public Task<RegistryPackage> Fetch(ExtensionLockEntry entry, CancellationToken cancellationToken) =>
        Fetch(entry, null, cancellationToken);

    internal static void ValidatePin(ExtensionLockEntry entry)
    {
        ExtensionAddresses.RequireReference(entry.Reference);
        ExtensionAddresses.RequireReference(entry.Resolved);
        ExtensionAddresses.RequirePublisher(entry.Publisher);
        if (!NamesRequestedRelease(entry) || !HasDigests(entry))
        {
            throw new ExtensionFailure(ExtensionFailureKind.Mismatched, entry.Reference, $"The lock entry for '{entry.Reference}' does not match the requested package and version range.");
        }
    }

    internal ExtensionPackages Preview() => new(origin, source, vendored, trust.Preview());

    internal void AcceptApprovals(ExtensionPackages preview) => trust.AcceptApprovals(preview.Trust);

    internal Task<RegistryPackage> Fetch(ExtensionLockEntry entry, VendoredExtensionStore? evidence, CancellationToken cancellationToken) =>
        Named(entry.Reference, () => FetchCore(entry, evidence, cancellationToken));

    static bool NamesRequestedRelease(ExtensionLockEntry entry) => entry.Resolved == ExtensionCatalog.Resolve(entry.Reference) &&
        ExtensionAddresses.IsVersion(entry.Version) && ExtensionVersionRange.Satisfies(entry.Range, entry.Version);

    static bool HasDigests(ExtensionLockEntry entry) => ExtensionHashes.IsWellFormed(entry.Digest) && ExtensionHashes.IsWellFormed(entry.ContractHash);

    static async Task<RegistryPackage> Named(string reference, Func<Task<RegistryPackage>> operation)
    {
        ExtensionAddresses.RequireReference(reference);
        try
        {
            return await operation();
        }
        catch (ExtensionFailure failure) when (failure.Reference != reference && failure.Reference != ExtensionAddresses.InvalidReference)
        {
            throw new ExtensionFailure(failure.Kind, reference, failure.Message);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or FormatException or InvalidOperationException or ArgumentException or InvalidDataException)
        {
            throw new ExtensionFailure(ExtensionFailureKind.Mismatched, reference, $"'{reference}' has invalid package metadata.");
        }
    }

    static byte[]? VerifiedNpmContract(RegistryPackage package) => package.Parts is [{ Name: NpmExtensionRegistry.TarballPart } tarball] &&
        ExtensionHashes.Of(tarball.Content) == package.Digest ? NpmExtensionRegistry.ContractIn(tarball.Content) : null;

    static ExtensionFailure InvalidArtifact(string reference) =>
        new(ExtensionFailureKind.Mismatched, reference, $"The artifact of '{reference}' does not match its digest or contract.");

    async Task<RegistryPackage> ResolveCore(ExtensionReference reference, string? lockedPublisher, CancellationToken cancellationToken)
    {
        var resolved = ExtensionCatalog.Resolve(reference.Reference);
        ExtensionAddresses.RequireReference(resolved);
        var registry = source ?? origin;
        var version = (await registry.Versions(resolved, cancellationToken))
            .Where(candidate => ExtensionAddresses.IsVersion(candidate) && ExtensionVersionRange.Satisfies(reference.Range, candidate))
            .OrderDescending(Comparer<string>.Create(ExtensionVersionRange.Compare))
            .FirstOrDefault()
            ?? throw new ExtensionFailure(ExtensionFailureKind.Unresolvable, reference.Reference, $"No release of '{reference.Reference}' ({resolved}) satisfies version '{reference.Range}'.");
        var package = await registry.Pull(resolved, version, cancellationToken)
            ?? throw new ExtensionFailure(ExtensionFailureKind.Unresolvable, reference.Reference, $"'{resolved}' {version} could not be pulled.");
        return await Admit(new(reference.Reference, resolved, version, lockedPublisher, source is null), package, cancellationToken);
    }

    async Task<RegistryPackage> FetchCore(ExtensionLockEntry entry, VendoredExtensionStore? evidence, CancellationToken cancellationToken)
    {
        ValidatePin(entry);
        var package = vendored.Read(entry.Digest) ?? evidence?.Read(entry.Digest);
        if (package is null && source is not null) package = await source.Pull(entry.Resolved, entry.Version, cancellationToken);
        var fromOrigin = package is null;
        package ??= await origin.Pull(entry.Resolved, entry.Version, cancellationToken);
        if (package is null)
        {
            throw new ExtensionFailure(ExtensionFailureKind.Unresolvable, entry.Reference, $"'{entry.Reference}' {entry.Version} ({entry.Digest}) could not be fetched from its source.");
        }

        ValidateLockedBytes(entry, package);
        return await Admit(new(entry.Reference, entry.Resolved, entry.Version, entry.Publisher, fromOrigin), package, cancellationToken);
    }

    void ValidateLockedBytes(ExtensionLockEntry entry, RegistryPackage package)
    {
        if (package.Digest != entry.Digest || ExtensionHashes.Of(package.Contract) != entry.ContractHash)
        {
            throw new ExtensionFailure(ExtensionFailureKind.Mismatched, entry.Reference, $"'{entry.Reference}' {entry.Version} is no longer what the lock pinned (expected {entry.Digest}).");
        }

        if (!vendored.ContractMatches(entry.Digest, package.Contract)) throw InvalidArtifact(entry.Reference);
    }

    async Task<RegistryPackage> Admit(Admission requested, RegistryPackage package, CancellationToken cancellationToken)
    {
        if (!requested.Matches(package)) throw InvalidArtifact(requested.Reference);

        var contract = package.Kind == ExtensionPackageKind.Npm
            ? VerifiedNpmContract(package)
            : OciExtensionRegistry.VerifiedContract(package.Digest, package.Parts);
        if (contract?.AsSpan().SequenceEqual(package.Contract) != true) throw InvalidArtifact(requested.Reference);

        await AuthenticateSignature(requested.Reference, package, cancellationToken);
        var verified = package with { Contract = contract };
        trust.Check(requested.Reference, verified, requested.LockedPublisher, requested.MayIntroduce);
        return verified;
    }

    async Task AuthenticateSignature(string reference, RegistryPackage package, CancellationToken cancellationToken)
    {
        if (package.Signature is not { } signature) return;
        ExtensionAddresses.RequirePublisher(signature.Publisher);
        if (package.Kind == ExtensionPackageKind.Npm && !await AuthenticatesNpmKey(package.Resolved, signature, cancellationToken))
        {
            throw new ExtensionFailure(ExtensionFailureKind.SignatureInvalid, reference, $"The signing key for '{reference}' is not authenticated by its npm registry.");
        }
    }

    Task<bool> AuthenticatesNpmKey(string resolved, SignatureEvidence signature, CancellationToken cancellationToken) => origin switch
    {
        RoutingExtensionRegistry routing => routing.AuthenticatesNpmKey(resolved, signature, cancellationToken),
        NpmExtensionRegistry npm => npm.AuthenticatesKey(resolved, signature, cancellationToken),
        _ => Task.FromResult(false)
    };

    sealed record Admission(string Reference, string Resolved, string Version, string? LockedPublisher, bool MayIntroduce)
    {
        ExtensionPackageKind Kind => Resolved.StartsWith("npm:", StringComparison.Ordinal) ? ExtensionPackageKind.Npm : ExtensionPackageKind.Oci;

        internal bool Matches(RegistryPackage package) => package.Kind == Kind && package.Resolved == Resolved && package.Version == Version;
    }
}
