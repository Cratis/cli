// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Serializes rotation across CLI processes. Only publishes access after durable replacement.</summary>
/// <param name="binding">binding for the bound Studio connection.</param>
/// <param name="grants">grants for the bound Studio connection.</param>
/// <param name="gate">gate for the bound Studio connection.</param>
/// <param name="refresh">refresh for the bound Studio connection.</param>
internal sealed class StudioMcpTokens(StudioMcpBinding binding, StudioMcpGrants grants, IDirectRefreshLock gate,
    Func<StudioMcpGrant, CancellationToken, Task<StudioOAuthTokens>> refresh)
{
    StudioOAuthTokens? _current;

    internal static IDirectRefreshLock SharedLock() => new DirectRefreshLock(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    internal static StudioMcpTokens Open(StudioMcpBinding binding, StudioMcpGrants grants) => new(binding, grants, SharedLock(), async (grant, token) =>
    {
        var endpoints = await new StudioOAuthDiscovery(StudioOAuthHttp.Client).Discover(binding, token);
        return await StudioOAuthTokens.Exchange(endpoints.Token, binding, new() { ["grant_type"] = "refresh_token", ["refresh_token"] = grant.RefreshToken }, token);
    });

    internal async Task<string> Access(string? rejected, CancellationToken cancellationToken)
    {
        await using var lease = await gate.Acquire(binding.Key, cancellationToken);
        var stored = await grants.Read(binding, cancellationToken) ?? throw new StudioSignInRequired();
        if (_current is { } cached && cached.Grant == stored && cached.Access != rejected && cached.Expires > DateTimeOffset.UtcNow.AddMinutes(1)) return cached.Access;
        _current = null;
        StudioOAuthTokens fresh;
        try
        {
            fresh = await refresh(stored, cancellationToken);
        }
        catch (StudioSignInRequired)
        {
            await grants.Delete(binding, cancellationToken);
            throw;
        }
        await grants.Save(fresh.Grant, CancellationToken.None);
        if (fresh.Access == rejected) throw new StudioSignInRequired();
        _current = fresh;
        return fresh.Access;
    }
}
