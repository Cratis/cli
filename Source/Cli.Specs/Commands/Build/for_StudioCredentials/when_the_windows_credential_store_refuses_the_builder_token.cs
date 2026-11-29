// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Direct;
using Cratis.Cli.Commands.Studio;

namespace Cratis.Cli.Commands.Build.for_StudioCredentials;

public class when_the_windows_credential_store_refuses_the_builder_token : Specification
{
    readonly StudioConfiguration _studio = new() { Url = "https://studio.example" };
    Exception? _error;

    async Task Because()
    {
        var credentials = new StudioCredentials(StudioCredentials.Select(false, "/home", "windows", new RefusingApi()));
        _error = await Catch.Exception(() => credentials.SaveBuilderToken(_studio, "token", CancellationToken.None));
    }

    [Fact] void should_propagate_the_failure() => _error.ShouldBeOfExactType<StudioMcpError>();
    [Fact] void should_name_the_builder_token() => _error!.Message.ShouldContain("builder token");
    [Fact] void should_not_report_a_sign_in_failure() => _error!.Message.ShouldNotContain("sign-in");

    sealed class RefusingApi : IWindowsCredentialApi
    {
        public string? Read(string target) => null;

        public void Write(string target, byte[] bytes) => throw new DirectAuthError("refused");

        public void Delete(string target)
        {
        }
    }
}
