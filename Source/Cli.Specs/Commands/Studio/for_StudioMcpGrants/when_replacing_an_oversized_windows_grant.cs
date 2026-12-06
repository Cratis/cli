// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Studio;
using Cratis.Cli.for_WindowsDirectSecrets.given;

namespace Cratis.Cli.Commands.Studio.for_StudioMcpGrants;

public class when_replacing_an_oversized_windows_grant : Specification
{
    readonly a_fake_credential_api _api = new();
    readonly StudioMcpBinding _binding = new("https://studio.example/", "org", "https://tools.example/mcp", "https://issuer.example/", StudioMcpBinding.PublicClient);
    Exception? _error;
    StudioMcpGrant? _retained;

    async Task Because()
    {
        var grants = new StudioMcpGrants(new WindowsStudioSecrets(_api));
        var original = new StudioMcpGrant(1, _binding, StudioMcpBinding.RequestedScopes, "original");
        await grants.Save(original, CancellationToken.None);
        _error = await Catch.Exception(() => grants.Save(original with { RefreshToken = new string('x', 2560) }, CancellationToken.None));
        _retained = await new StudioMcpGrants(new WindowsStudioSecrets(_api)).Read(_binding, CancellationToken.None);
    }

    [Fact] void should_fail_closed() => _error.ShouldBeOfExactType<StudioMcpError>();
    [Fact] void should_not_attempt_the_oversized_write() => _api.Writes.ShouldEqual(1);
    [Fact] void should_retain_the_original_renewal_credential() => _retained.RefreshToken.ShouldEqual("original");
    [Fact] void should_keep_the_complete_binding_across_processes() => _retained.Binding.ShouldEqual(_binding);
}
