// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Direct;
using Cratis.Cli.for_WindowsDirectSecrets.given;

namespace Cratis.Cli.Commands.Studio.for_StudioMcpTokens;

public class when_renewal_is_refused : Specification
{
    Exception? _refused;
    StudioMcpGrant? _remaining;
    int _exchanges;

    async Task Because()
    {
        var binding = new StudioMcpBinding("https://studio.example/", "org", "https://tools.example/mcp", "https://issuer.example/", StudioMcpBinding.PublicClient);
        var grants = new StudioMcpGrants(new WindowsStudioSecrets(new a_fake_credential_api()));
        await grants.Save(new(1, binding, StudioMcpBinding.RequestedScopes, "original"), CancellationToken.None);
        var gate = Substitute.For<IDirectRefreshLock>();
        gate.Acquire(binding.Key, CancellationToken.None).Returns(Task.FromResult(Substitute.For<IAsyncDisposable>()));
        var provider = new StudioMcpTokens(binding, grants, gate, (_, _) =>
        {
            _exchanges++;
            throw new StudioSignInRequired();
        });
        _refused = await Catch.Exception(() => provider.Access(null, CancellationToken.None));
        _remaining = await grants.Read(binding, CancellationToken.None);
        await Catch.Exception(() => provider.Access(null, CancellationToken.None));
    }

    [Fact] void should_require_a_new_interactive_sign_in() => _refused.ShouldBeOfExactType<StudioSignInRequired>();
    [Fact] void should_remove_the_unusable_grant() => _remaining.ShouldBeNull();
    [Fact] void should_not_keep_posting_a_refused_credential() => _exchanges.ShouldEqual(1);
}
