// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Cli.Commands.Build;
using Cratis.Cli.Commands.Direct;
using Cratis.Cli.Commands.Studio.given;

namespace Cratis.Cli.Commands.Studio.for_StudioSelection;

public class when_switching_organizations
{
    [Theory]
    [InlineData("wrong organization")]
    [InlineData("superseded")]
    [InlineData("retry cleanup")]
    public async Task should_publish_only_the_current_verified_candidate_and_clean_both_stores(string scenario)
    {
        var a = an_oauth_server.Binding;
        var b = a with { Organization = "B" };
        var prior = new StudioConfiguration { Url = a.StudioUrl, Organization = a.Organization, McpUrl = a.Resource, McpIssuer = a.Issuer };
        var candidate = prior with { Organization = b.Organization };
        CliConfiguration live = new() { Studio = prior };
        var lease = Substitute.For<IDirectRefreshLock>();
        lease.Acquire(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(Substitute.For<IAsyncDisposable>()));
        var grants = await an_oauth_server.Seed();
        var native = new Legacy(prior, candidate);
        var file = new Legacy(prior, candidate) { Fail = scenario == "retry cleanup" };
        var selection = new StudioSelection(live, candidate)
        {
            Lease = lease,
            Configurations = new(lease, () => new() { Studio = live.Studio, PendingStudio = live.PendingStudio }, updated => live = updated),
            Cleanup = (studio, ct) => StudioCredentials.DeleteLegacy(studio, native, file, ct)
        };
        await selection.Stage(CancellationToken.None);
        live.Studio.ShouldEqual(prior);
        live.PendingStudio.ShouldEqual(candidate);
        var pending = scenario == "superseded" ? candidate with { Organization = "C" } : candidate;
        live.PendingStudio = pending;
        Task Publish() => selection.Publish((b, grants, new(1, b, StudioMcpBinding.RequestedScopes, "replacement")), CancellationToken.None);
        var count = 0;
        var organization = scenario == "wrong organization" ? a.Organization : b.Organization;
        using var http = new HttpClient(new an_oauth_server(_ => ++count switch
        {
            1 => an_oauth_server.Json("""{"jsonrpc":"2.0","id":1,"result":{"protocolVersion":"2025-03-26"}}"""),
            2 => new HttpResponseMessage(HttpStatusCode.Accepted),
            _ => an_oauth_server.Json($$"""{"jsonrpc":"2.0","id":2,"result":{"structuredContent":{"organization":"{{organization}}"} } }""")
        }));
        var client = new StudioMcpClient(http, new Uri(b.Resource), (_, _) => Task.FromResult("fixture"));
        (await Catch.Exception(async () =>
        {
            await StudioSignIn.Verify(client, b, CancellationToken.None);
            await Publish();
        })).ShouldNotBeNull();
        live.Studio.ShouldEqual(prior);
        live.PendingStudio.ShouldEqual(pending);
        (await grants.Read(a, CancellationToken.None))!.RefreshToken.ShouldEqual("original");
        (await grants.Read(b, CancellationToken.None)).ShouldBeNull();
        if (scenario != "retry cleanup") return;
        await Publish();
        live.Studio.ShouldEqual(candidate);
        live.PendingStudio.ShouldBeNull();
        native.Keys.Single().ShouldEqual("unrelated");
        file.Keys.Single().ShouldEqual("unrelated");
    }

    sealed class Legacy(StudioConfiguration a, StudioConfiguration b) : IDirectSecretStore
    {
        internal HashSet<string> Keys { get; } = [a.LegacyToolKey, b.LegacyToolKey, "unrelated"];
        internal bool Fail { get; set; }

        public Task<string?> Read(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task Write(string key, string value, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task Delete(string key, CancellationToken cancellationToken)
        {
            if (Fail)
            {
                Fail = false;
                throw new IOException();
            }
            Keys.Remove(key);
            return Task.CompletedTask;
        }
    }
}
