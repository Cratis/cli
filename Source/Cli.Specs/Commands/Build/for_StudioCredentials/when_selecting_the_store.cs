// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Direct;
using Cratis.Cli.Commands.Studio;
using Cratis.Cli.for_WindowsDirectSecrets.given;

namespace Cratis.Cli.Commands.Build.for_StudioCredentials;

public class when_selecting_the_store : Specification
{
    IDirectSecretStore _windows;
    IDirectSecretStore _macos;
    IDirectSecretStore _linux;

    void Because()
    {
        _windows = StudioCredentials.Select(false, "/home", "windows", new a_fake_credential_api());
        _macos = StudioCredentials.Select(false, "/home", "macos");
        _linux = StudioCredentials.Select(false, "/home", "linux");
    }

    [Fact] void should_use_the_opaque_store_on_windows() => _windows.ShouldBeOfExactType<WindowsStudioSecrets>();
    [Fact] void should_keep_the_direct_store_on_macos() => _macos.GetType().ShouldEqual(DirectSecretStores.Select(false, "/home", "macos").GetType());
    [Fact] void should_keep_the_direct_store_on_linux() => _linux.GetType().ShouldEqual(DirectSecretStores.Select(false, "/home", "linux").GetType());
}
