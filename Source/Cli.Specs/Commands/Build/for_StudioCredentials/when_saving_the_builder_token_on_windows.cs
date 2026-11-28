// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.for_WindowsDirectSecrets.given;

namespace Cratis.Cli.Commands.Build.for_StudioCredentials;

public class when_saving_the_builder_token_on_windows : Specification
{
    const string Token = "opaque-builder-token_0123456789-abcdefghijklmnop";
    readonly a_fake_credential_api _api = new();
    readonly StudioConfiguration _studio = new() { Url = "https://studio.example" };
    string? _read;
    string? _stored;

    async Task Because()
    {
        var credentials = new StudioCredentials(StudioCredentials.Select(false, "/home", "windows", _api));
        await credentials.SaveBuilderToken(_studio, Token, CancellationToken.None);
        _read = await credentials.BuilderToken(_studio, CancellationToken.None);
        _stored = _api.Read("Cratis.Direct." + _studio.BuilderTokenKey);
    }

    [Fact] void should_read_the_token_back() => _read.ShouldEqual(Token);
    [Fact] void should_keep_the_existing_credential_target() => _stored.ShouldEqual(Token);
}
