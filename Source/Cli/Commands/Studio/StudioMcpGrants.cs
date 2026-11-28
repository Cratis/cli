// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Stores versioned Studio grants in a native credential store, never the builder's optional file store.</summary>
/// <param name="store">The selected native store.</param>
internal sealed class StudioMcpGrants(IDirectSecretStore store)
{
    internal static StudioMcpGrants Open() => new(OperatingSystem.IsWindows()
        ? new WindowsStudioSecrets(new NativeWindowsCredentialApi())
        : DirectSecretStores.Select(false, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));

    internal static bool IsValid(StudioMcpGrant grant) => grant.Version == 1 && !string.IsNullOrWhiteSpace(grant.RefreshToken) &&
        grant.Scopes is not null && StudioMcpBinding.RequestedScopes.Split(' ').ToHashSet(StringComparer.Ordinal)
            .SetEquals(grant.Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    internal async Task<StudioMcpGrant?> Read(StudioMcpBinding binding, CancellationToken cancellationToken)
    {
        var value = await store.Read(binding.Key, cancellationToken);
        if (value is null) return null;
        try
        {
            var grant = JsonSerializer.Deserialize<StudioMcpGrant>(value);
            if (grant is not null && grant.Binding == binding && IsValid(grant)) return grant;
        }
        catch (JsonException)
        {
            // The parse error can contain stored data.
        }

        throw new StudioMcpError("Invalid Studio sign-in. Run `cratis build connect` to sign in again.");
    }

    internal Task Save(StudioMcpGrant grant, CancellationToken cancellationToken)
    {
        if (!IsValid(grant)) throw new StudioMcpError("Could not save Studio sign-in: invalid grant.");
        return store.Write(grant.Binding.Key, JsonSerializer.Serialize(grant), cancellationToken);
    }

    internal Task Delete(StudioMcpBinding binding, CancellationToken cancellationToken) => store.Delete(binding.Key, cancellationToken);
}
