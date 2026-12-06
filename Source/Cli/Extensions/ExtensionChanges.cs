// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Extensions;
using Cratis.Screenplay.Syntax;

namespace Cratis.Cli.Extensions;

/// <summary>
/// Describes how a contract changes when a reference moves to another release.
/// </summary>
public static class ExtensionChanges
{
    /// <summary>
    /// Compares a candidate contract with the cached contract of the locked release, and checks model uses.
    /// </summary>
    /// <param name="workspace">The model root.</param>
    /// <param name="cache">The cache holding the locked contract.</param>
    /// <param name="old">The current entry, or <see langword="null"/> when the reference is not locked.</param>
    /// <param name="entry">The entry the reference would move to.</param>
    /// <param name="package">The candidate package.</param>
    /// <returns>The change.</returns>
    public static ExtensionChange Describe(ExtensionWorkspace workspace, ExtensionCache cache, ExtensionLockEntry? old, ExtensionLockEntry entry, RegistryPackage package)
    {
        var reference = workspace.References.First(item => item.Reference == entry.Reference);
        var previous = old is null ? null : new Baseline(old.Version, ParsePinned(old, cache.TryRead(old.Digest) ?? new ExtensionCache(workspace.VendorFolder).TryRead(old.Digest)));
        return Describe(workspace.Application, previous, entry, ResolveCandidate(reference, entry, package.Contract));
    }

    internal static ExtensionContract ParsePinned(ExtensionLockEntry entry, byte[]? contract)
    {
        if (contract is null || ExtensionHashes.Of(contract) != entry.ContractHash)
        {
            throw new ExtensionFailure(ExtensionFailureKind.Mismatched, entry.Reference, $"The contract of '{entry.Reference}' {entry.Version} is missing or does not match the lock.");
        }

        return Parse(entry, contract);
    }

    internal static ExtensionResolution ResolveCandidate(ExtensionReference reference, ExtensionLockEntry entry, byte[] contract)
    {
        // The resolver does not propagate all parser diagnostics, so validate the original parse as well.
        Parse(entry, contract);
        var temporary = Directory.CreateTempSubdirectory("cratis-extension-");
        try
        {
            var candidate = new ExtensionCache(temporary.FullName);
            candidate.Store(entry.Digest, contract);
            var extensionLock = ExtensionLock.Empty.With(entry);
            var resolution = new ExtensionContractResolver(candidate, ExtensionResolutionMode.Strict).Resolve([reference.Syntax], extensionLock);
            RequireValid(entry, resolution.Diagnostics);
            if (!resolution.Contracts.ContainsKey(entry.Reference)) throw InvalidContract(entry);
            return resolution;
        }
        finally
        {
            temporary.Delete(true);
        }
    }

    internal static ExtensionChange Describe(ApplicationSyntax application, Baseline? previous, ExtensionLockEntry entry, ExtensionResolution resolution)
    {
        var offered = resolution.Contracts[entry.Reference];
        var added = previous is null ? [] : ExtensionContractDiff.Added(previous.Contract, offered);
        var removed = previous is null ? [] : ExtensionContractDiff.Removed(previous.Contract, offered);

        // Resolve only this pin so unrelated failures remain independent, but check every system that uses it.
        var uses = new ExtensionUseSites(resolution).Check(application).Select(Format);
        return new(entry.Reference, previous?.Version, entry.Version, added, removed, [.. uses]);
    }

    static ExtensionContract Parse(ExtensionLockEntry entry, byte[] contract)
    {
        var parsed = ExtensionContractParser.Parse(ExtensionCache.Decode(contract), $"{entry.Reference}@{entry.Version}/contract.play");
        RequireValid(entry, parsed.Diagnostics);
        return parsed.Value ?? throw InvalidContract(entry);
    }

    static void RequireValid(ExtensionLockEntry entry, IEnumerable<Diagnostic> diagnostics)
    {
        var errors = diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(Format).ToArray();
        if (errors.Length > 0) throw InvalidContract(entry, string.Join("; ", errors));
    }

    static ExtensionFailure InvalidContract(ExtensionLockEntry entry, string? details = null) =>
        new(ExtensionFailureKind.Mismatched, entry.Reference, $"The contract of '{entry.Reference}' {entry.Version} is not valid.{(details is null ? string.Empty : $" {details}")}");

    static string Format(Diagnostic diagnostic) =>
        $"{diagnostic.Location.Path}:{diagnostic.Location.Line}:{diagnostic.Location.Column}: {diagnostic.Code}: {diagnostic.Message}";

    internal sealed record Baseline(string Version, ExtensionContract Contract);
}
