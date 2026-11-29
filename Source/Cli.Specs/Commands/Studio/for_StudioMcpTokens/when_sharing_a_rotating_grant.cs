// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Cli.Commands.Direct;
using Cratis.Cli.Commands.Studio.given;

namespace Cratis.Cli.Commands.Studio.for_StudioMcpTokens;

public class when_sharing_a_rotating_grant
{
    static readonly StudioMcpBinding Binding = an_oauth_server.Binding;

    [Fact]
    public async Task cancellation_after_redemption_must_save_the_replacement()
    {
        using var caller = new CancellationTokenSource();
        var grants = await an_oauth_server.Seed();
        var provider = new StudioMcpTokens(Binding, grants, Gate(), async (grant, token) =>
        {
            await caller.CancelAsync();
            token.ThrowIfCancellationRequested();
            return Rotate(grant);
        });
        (await Catch.Exception(() => provider.Access(null, caller.Token))).ShouldBeOfExactType<OperationCanceledException>();
        (await grants.Read(Binding, CancellationToken.None))!.RefreshToken.ShouldEqual("original+");
    }

    [Fact]
    public async Task a_waiting_process_must_exchange_the_newest_refresh_token()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var grants = await an_oauth_server.Seed();
            var inside = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var first = new StudioMcpTokens(Binding, grants, new DirectRefreshLock(directory.FullName), async (grant, _) =>
            {
                inside.SetResult();
                await release.Task.WaitAsync(TimeSpan.FromSeconds(5));
                return Rotate(grant);
            });
            var second = new StudioMcpTokens(Binding, grants, new DirectRefreshLock(directory.FullName), (grant, _) => Task.FromResult(Rotate(grant)));
            var one = first.Access(null, CancellationToken.None);
            await inside.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            var two = second.Access(null, CancellationToken.None);
            release.SetResult();
            await Task.WhenAll(one, two);
            (await grants.Read(Binding, CancellationToken.None))!.RefreshToken.ShouldEqual("original++");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Theory]
    [InlineData("binding")]
    [InlineData("scope")]
    [InlineData("failed replacement")]
    public async Task should_not_authorize_a_tool_with_an_invalid_or_unpublished_grant(string failure)
    {
        var store = Substitute.For<IDirectSecretStore>();
        var grant = new StudioMcpGrant(1, failure == "binding" ? Binding with { Organization = "other" } : Binding, failure == "scope" ? "studio:mcp:read" : StudioMcpBinding.RequestedScopes, "old");
        store.Read(Binding.Key, Arg.Any<CancellationToken>()).Returns(Task.FromResult<string?>(JsonSerializer.Serialize(grant)));
        store.Write(Binding.Key, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromException(new StudioMcpError("Unavailable")));
        var exchanged = 0;
        var provider = new StudioMcpTokens(Binding, new(store), Gate(), Exchange);
        var server = new an_oauth_server(_ => throw new InvalidOperationException());
        using var http = new HttpClient(server);
        var tool = new StudioMcpClient(http, new Uri(Binding.Resource), provider.Access);
        (await Catch.Exception(() => tool.Call("studio_whoami", [], CancellationToken.None))).ShouldBeOfExactType<StudioMcpError>();
        exchanged.ShouldEqual(failure == "failed replacement" ? 1 : 0);
        server.Requests.ShouldEqual(0);

        Task<StudioOAuthTokens> Exchange(StudioMcpGrant g, CancellationToken token)
        {
            exchanged++;
            return Task.FromResult(Rotate(g));
        }
    }

    static IDirectRefreshLock Gate()
    {
        var gate = Substitute.For<IDirectRefreshLock>();
        gate.Acquire(Binding.Key, Arg.Any<CancellationToken>()).Returns(Task.FromResult(Substitute.For<IAsyncDisposable>()));
        return gate;
    }

    static StudioOAuthTokens Rotate(StudioMcpGrant grant) => new("access", DateTimeOffset.UtcNow.AddHours(1), grant with { RefreshToken = grant.RefreshToken + "+" });
}
