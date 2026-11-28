// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Direct;
using Cratis.Cli.for_WindowsDirectSecrets.given;

namespace Cratis.Cli.Commands.Build.for_StudioCredentials;

public class when_selecting_the_insecure_file_store_on_windows : Specification
{
    Exception? _error;

    void Because() => _error = Catch.Exception(() => StudioCredentials.Select(true, "/home", "windows", new a_fake_credential_api()));

    [Fact] void should_refuse_plaintext_storage() => _error.ShouldBeOfExactType<DirectAuthError>();
}
