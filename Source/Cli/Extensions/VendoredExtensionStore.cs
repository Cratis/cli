// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Extensions;

namespace Cratis.Cli.Extensions;

/// <summary>
/// Reads and writes packages vendored into a folder laid out <c language="csharp">&lt;digest with ':' as '-'&gt;/</c>, holding <c language="csharp">contract.extension</c>
/// (the same file the Screenplay compiler reads from its <c language="csharp">extensions</c> folder), <c language="csharp">package.json</c> and the artifact <c language="csharp">parts/</c>.
/// </summary>
/// <param name="root">The folder.</param>
public class VendoredExtensionStore(string root) : IExtensionRegistry, IExtensionDestination
{
    /// <summary>The publisher recorded for a package without a signature of its own; never trusted on its own.</summary>
    public const string Publisher = "vendored";

    const string DescriptorFile = "package.json";
    const string ContractFile = "contract.extension";

    static readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <inheritdoc/>
    public string Description => root;

    /// <summary>
    /// Gets the folder of a digest.
    /// </summary>
    /// <param name="digest">The package digest.</param>
    /// <returns>The folder.</returns>
    public string FolderOf(string digest) => Path.Combine(root, digest.Replace(':', '-'));

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> Versions(string resolved, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>([.. Descriptors().Where(descriptor => descriptor.Resolved == resolved).Select(descriptor => descriptor.Version)]);

    /// <inheritdoc/>
    public Task<RegistryPackage?> Pull(string resolved, string version, CancellationToken cancellationToken) =>
        Task.FromResult(Descriptors().FirstOrDefault(descriptor => descriptor.Resolved == resolved && descriptor.Version == version) is { } descriptor ? Read(descriptor.Digest) : null);

    /// <summary>
    /// Reads the package of a digest.
    /// </summary>
    /// <param name="digest">The package digest.</param>
    /// <returns>The package, or <see langword="null"/> when the folder does not hold it.</returns>
    /// <exception cref="ExtensionFailure">The copy has incomplete or invalid evidence.</exception>
    public RegistryPackage? Read(string digest) => ExtensionHashes.IsWellFormed(digest) ? Read(FolderOf(digest), digest) : null;

    /// <inheritdoc/>
    public async Task Push(RegistryPackage package, CancellationToken cancellationToken)
    {
        if (!ExtensionHashes.IsWellFormed(package.Digest)) throw InvalidCopy();
        cancellationToken.ThrowIfCancellationRequested();
        var staging = Path.Combine(root, Guid.NewGuid().ToString("N"));
        var copy = Path.Combine(staging, "copy");
        try
        {
            await Write(copy, package, cancellationToken);
            var staged = Read(copy, package.Digest);
            if (staged is null || !SameCopy(staged, package)) throw InvalidCopy();
            ValidateCopy(staged);
            cancellationToken.ThrowIfCancellationRequested();
            Promote(copy, staged);
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
    }

    internal bool ContainsEvidence(string digest) => File.Exists(Path.Combine(FolderOf(digest), DescriptorFile));

    internal async Task StoreEvidence(RegistryPackage package, CancellationToken cancellationToken)
    {
        var target = FolderOf(package.Digest);
        if (ContainsEvidence(package.Digest)) return;
        Directory.CreateDirectory(root);
        var staging = Path.Combine(root, Guid.NewGuid().ToString("N"));
        try
        {
            await Write(staging, package, cancellationToken);
            Directory.Move(staging, target);
        }
        catch (IOException) when (ContainsEvidence(package.Digest))
        {
            // Another restore populated this digest while the evidence was being written.
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
    }

    internal bool ContractMatches(string digest, byte[] contract)
    {
        var path = Path.Combine(FolderOf(digest), ContractFile);
        return !File.Exists(path) || File.ReadAllBytes(path).AsSpan().SequenceEqual(contract);
    }

    static RegistryPackage? Read(string folder, string digest)
    {
        var path = Path.Combine(folder, DescriptorFile);
        if (!File.Exists(path)) return null;
        try
        {
            var descriptor = JsonSerializer.Deserialize<VendoredDescriptor>(File.ReadAllText(path), _options);
            if (descriptor?.Digest != digest || descriptor.Parts is null) throw InvalidCopy();
            var contract = File.ReadAllBytes(Path.Combine(folder, ContractFile));
            var parts = descriptor.Parts.Select(part => ReadPart(folder, part)).ToArray();
            var signature = descriptor.Signature is null ? null : new SignatureEvidence(descriptor.Signature.Publisher, descriptor.Signature.Anchor, descriptor.Signature.PublicKey, descriptor.Signature.Payload, descriptor.Signature.Signature);
            return new(descriptor.Kind, descriptor.Resolved, descriptor.Version, digest, contract, parts, signature);
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            throw InvalidCopy();
        }
    }

    static void ValidateCopy(RegistryPackage package)
    {
        if (package.VerifiedContract()?.AsSpan().SequenceEqual(package.Contract) != true) throw InvalidCopy();
        if (package.Signature is not { } signature)
        {
            throw new ExtensionFailure(ExtensionFailureKind.NotSigned, package.Resolved, $"'{package.Resolved}' {package.Version} is not signed, so it cannot be used.");
        }

        if (!signature.Verifies() || !signature.BindsTo(package))
        {
            throw new ExtensionFailure(ExtensionFailureKind.SignatureInvalid, package.Resolved, $"The signature of '{package.Resolved}' {package.Version} is not valid for {package.Digest}.");
        }
    }

    static bool SameCopy(RegistryPackage first, RegistryPackage second) =>
        first.Kind == second.Kind && first.Resolved == second.Resolved && first.Version == second.Version &&
        first.Contract.AsSpan().SequenceEqual(second.Contract) && first.Parts.Count == second.Parts.Count &&
        first.Parts.Zip(second.Parts, SamePart).All(matches => matches) && SameSignature(first.Signature, second.Signature);

    static bool SamePart(ArtifactPart first, ArtifactPart second) =>
        first.Name == second.Name && first.MediaType == second.MediaType && first.Content.AsSpan().SequenceEqual(second.Content);

    static bool SameSignature(SignatureEvidence? first, SignatureEvidence? second) => first is null ? second is null :
        second is not null && first.Publisher == second.Publisher && first.Anchor == second.Anchor &&
        first.PublicKey.AsSpan().SequenceEqual(second.PublicKey) && first.Payload.AsSpan().SequenceEqual(second.Payload) &&
        first.Signature.AsSpan().SequenceEqual(second.Signature);

    static ArtifactPart ReadPart(string folder, VendoredPart part)
    {
        if (part is null || string.IsNullOrEmpty(part.Name)) throw InvalidCopy();
        if (!IsFileName(part.Name)) throw InvalidCopy();
        return new(part.Name, part.MediaType, File.ReadAllBytes(Path.Combine(folder, "parts", part.Name)));
    }

    static bool IsFileName(string name) => !string.IsNullOrEmpty(name) && Path.GetFileName(name) == name && !name.Contains('\\') && !IsRelativeDirectory(name);

    static bool IsRelativeDirectory(string name) => name == "." || name == "..";

    static ExtensionFailure InvalidCopy() => new(ExtensionFailureKind.Mismatched, "extension artifact", "The stored extension artifact has invalid or incomplete evidence.");

    static async Task Write(string folder, RegistryPackage package, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.Combine(folder, "parts"));
        await File.WriteAllBytesAsync(Path.Combine(folder, ContractFile), package.Contract, cancellationToken);
        foreach (var part in package.Parts)
        {
            if (!IsFileName(part.Name)) throw InvalidCopy();
            await File.WriteAllBytesAsync(Path.Combine(folder, "parts", part.Name), part.Content, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var signature = package.Signature is null ? null : new VendoredSignature(package.Signature.Publisher, package.Signature.Anchor, package.Signature.PublicKey, package.Signature.Payload, package.Signature.Signature);
        var descriptor = new VendoredDescriptor(package.Kind, package.Resolved, package.Version, package.Digest, [.. package.Parts.Select(part => new VendoredPart(part.Name, part.MediaType))], signature);
        await File.WriteAllTextAsync(Path.Combine(folder, DescriptorFile), JsonSerializer.Serialize(descriptor, _options) + "\n", cancellationToken);
    }

    void Promote(string copy, RegistryPackage package)
    {
        var target = FolderOf(package.Digest);
        try
        {
            Directory.Move(copy, target);
        }
        catch (IOException) when (Directory.Exists(target) || File.Exists(target))
        {
            if (Read(package.Digest) is { } existing && SameCopy(existing, package)) return;
            throw new ExtensionFailure(ExtensionFailureKind.Mismatched, package.Resolved, $"The vendor destination already holds a different copy at {package.Digest}.");
        }
    }

    IEnumerable<VendoredDescriptor> Descriptors() =>
        !Directory.Exists(root)
            ? []
            : Directory.GetDirectories(root)
                .Select(folder => Path.Combine(folder, DescriptorFile))
                .Where(File.Exists)
                .Select(path => JsonSerializer.Deserialize<VendoredDescriptor>(File.ReadAllText(path), _options)!);

    sealed record VendoredPart(string Name, string MediaType);

    sealed record VendoredSignature(string Publisher, SignatureAnchor Anchor, byte[] PublicKey, byte[] Payload, byte[] Signature);

    sealed record VendoredDescriptor(ExtensionPackageKind Kind, string Resolved, string Version, string Digest, IReadOnlyList<VendoredPart> Parts, VendoredSignature? Signature);
}
