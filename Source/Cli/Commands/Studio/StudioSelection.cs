// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Build;
using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Stages registration independently of selection, then merges only the verified Studio fields.</summary>
/// <param name="snapshot">The public selections observed when connect started.</param>
/// <param name="candidate">The registered candidate, not yet active.</param>
internal sealed class StudioSelection(CliConfiguration snapshot, StudioConfiguration candidate)
{
    readonly DirectConfigurationStore _configurations = new(StudioMcpTokens.SharedLock());

    internal Task Stage(CancellationToken cancellationToken) => _configurations.Update(
    (latest, save) =>
    {
        Check(latest, snapshot.PendingStudio);
        latest.PendingStudio = candidate;
        save();
        return Task.FromResult(true);
    },
    cancellationToken);

    internal Task Publish(StudioMcpBinding binding, StudioMcpGrants grants, StudioMcpGrant? grant, CancellationToken cancellationToken) => _configurations.Update(
    async (latest, save) =>
    {
        Check(latest, candidate);
        await using var lease = await StudioMcpTokens.SharedLock().Acquire(binding.Key, cancellationToken);
        var old = await grants.Read(binding, cancellationToken);
        if (old is null && grant is null) throw new StudioSignInRequired();
        await StudioCredentials.DeleteLegacy(candidate, cancellationToken);
        if (latest.Studio is { } prior && prior.LegacyToolKey != candidate.LegacyToolKey) await StudioCredentials.DeleteLegacy(prior, cancellationToken);
        if (grant is not null) await grants.Save(grant, cancellationToken);
        try
        {
            latest.Studio = candidate with { McpUrl = binding.Resource, McpIssuer = binding.Issuer };
            latest.PendingStudio = null;
            save();
        }
        catch when (grant is not null)
        {
            if (old is null) await grants.Delete(binding, CancellationToken.None);
            else await grants.Save(old, CancellationToken.None);
            throw;
        }
        return true;
    },
    cancellationToken);

    void Check(CliConfiguration latest, StudioConfiguration? expectedPending)
    {
        if (latest.Studio != snapshot.Studio || latest.PendingStudio != expectedPending) throw new StudioMcpError("The Studio selection changed. Run `cratis build connect` again.");
    }
}
