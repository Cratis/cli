// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Extension;
using Spectre.Console.Cli;

namespace Cratis.Cli.Extensions.for_BackendRuntimeCheck;

public class when_verifying_from_the_command : Cratis.Cli.Extensions.given.a_valid_package
{
    [Theory]
    [InlineData("relative")]
    [InlineData("file:///socket")]
    [InlineData("https://user:password@localhost")]
    [InlineData("https://localhost/path")]
    [InlineData("https://localhost/?query")]
    [InlineData("https://localhost/#fragment")]
    async Task should_return_a_validation_error_for_invalid_addresses(string address) =>
        (await RunCommand(address, strict: false)).ShouldEqual(ExitCodes.ValidationError);

    [Theory]
    [InlineData(false, ExitCodes.Success)]
    [InlineData(true, ExitCodes.ValidationError)]
    async Task should_not_claim_a_handshake_without_an_address(bool strict, int expectedExitCode)
    {
        PrepareBackendOnlyPackage();
        (await RunCommand(null, strict)).ShouldEqual(expectedExitCode);
    }

    [Fact]
    async Task should_pass_the_address_to_the_backend_check()
    {
        PrepareBackendOnlyPackage();
        await using var backend = new given.test_backend();
        await backend.Start();
        (await RunCommand(backend.Address.ToString(), strict: true)).ShouldEqual(ExitCodes.Success);
        backend.Service.HealthAfterDescribe.ShouldBeTrue();
    }

    void PrepareBackendOnlyPackage()
    {
        Write("contract.play", Contract[..Contract.IndexOf("  component Card", StringComparison.Ordinal)] + "  backend runtime dotnet 9 assembly \"backend/Demo.dll\"\n");
        Write(".extensionignore", "frontend/\nplaceholders/\n");
    }

    Task<int> RunCommand(string? address, bool strict)
    {
        var app = new CommandApp<VerifyExtensionCommand>();
        var args = new List<string> { Folder, "--root", Folder, "-o", "json" };
        if (address is not null) args.AddRange(["--backend", address]);
        if (strict) args.Add("--strict");
        return app.RunAsync(args, TestContext.Current.CancellationToken);
    }
}
