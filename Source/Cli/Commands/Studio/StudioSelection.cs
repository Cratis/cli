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
    internal IDirectRefreshLock Lease { get; init; } = StudioMcpTokens.SharedLock();
    internal DirectConfigurationStore Configurations { get; init; } = DirectConfigurationStore.Open();
    internal Func<StudioConfiguration, CancellationToken, Task> Cleanup { get; init; } = StudioCredentials.DeleteLegacy;
    internal Func<StudioConfiguration, StudioCredentials> CredentialsFor { get; init; } = StudioCredentials.For;

    internal bool HasActiveBuilder => snapshot.Studio?.BuilderId is not null;

    internal Task Stage(CancellationToken cancellationToken, Func<Action, Task>? withBuilderToken = null) => Configurations.Update(
    async (latest, save) =>
    {
        Check(latest, snapshot.PendingStudio);
        latest.PendingStudio = candidate;
        await Commit(save, withBuilderToken, cancellationToken);
        return true;
    },
    cancellationToken);

    internal Task Publish(
        (StudioMcpBinding Binding, StudioMcpGrants Grants, StudioMcpGrant? Grant) signIn,
        CancellationToken cancellationToken,
        Func<Action, Task>? withBuilderToken = null) => Configurations.Update(
    async (latest, save) =>
    {
        Check(latest, withBuilderToken is null ? candidate : snapshot.PendingStudio);
        var (binding, grants, grant) = signIn;
        await using var lease = await Lease.Acquire(binding.Key, cancellationToken);
        var old = await grants.Read(binding, cancellationToken);
        if (old is null && grant is null) throw new StudioSignInRequired();
        await Cleanup(candidate, cancellationToken);
        var prior = latest.Studio;
        if (prior is not null && prior.LegacyToolKey != candidate.LegacyToolKey) await Cleanup(prior, cancellationToken);
        if (grant is not null) await grants.Save(grant, cancellationToken);
        try
        {
            latest.Studio = candidate with { McpUrl = binding.Resource, McpIssuer = binding.Issuer };
            latest.PendingStudio = null;
            await Commit(save, withBuilderToken, cancellationToken, prior);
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

    async Task Commit(Action save, Func<Action, Task>? withBuilderToken, CancellationToken cancellationToken, StudioConfiguration? prior = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (withBuilderToken is null)
        {
            save();
            return;
        }

        await withBuilderToken(save);
        await DeleteReplacedBuilderToken(prior);
    }

    async Task DeleteReplacedBuilderToken(StudioConfiguration? prior)
    {
        try
        {
            if (prior?.BuilderId is not null && prior.BuilderTokenKey != candidate.BuilderTokenKey)
            {
                await CredentialsFor(prior).DeleteBuilderToken(prior);
            }
        }
        catch
        {
            // Publication already succeeded. Do not fail connect or report credential store details.
        }
    }

    void Check(CliConfiguration latest, StudioConfiguration? expectedPending)
    {
        if (latest.Studio != snapshot.Studio || latest.PendingStudio != expectedPending) throw new StudioMcpError("The Studio selection changed. Run `cratis build connect` again.");
    }
}
