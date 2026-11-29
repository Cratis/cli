// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Cli.Commands.Extension;
using Cratis.Cli.Extensions.Verification;
using Cratis.Cli.Extensions.Verification.Backend;
using Cratis.Screenplay.Extensions;
using Cratis.Stage.Extensions.Protocol;
using Grpc.Core;

namespace Cratis.Cli.Extensions.for_BackendRuntimeCheck;

public class when_handshaking_with_a_test_instance : Specification
{
    static readonly ExtensionContract _contract = new("Demo", default!) { Abilities = [new("Ping", "idempotent", [], [], [], default!)] };

    [Fact]
    async Task should_describe_the_package_and_check_health_without_stage_credentials()
    {
        await using var backend = new given.test_backend();
        await backend.Start();
        var result = await Run(backend.Address, new(PackageDigest: "sha256:test") { PackageVersion = "2.1.0" });
        result.Status.ShouldEqual(VerifyStatus.Passed);
        var request = await backend.Service.Received.Task;
        request.ProtocolVersion.Major.ShouldEqual(1);
        request.ProtocolVersion.Minor.ShouldEqual(0);
        request.PackageDigest.ShouldEqual("sha256:test");
        request.HostEndpoint.ShouldBeEmpty();
        request.SessionToken.ShouldBeEmpty();
        backend.Service.HealthAfterDescribe.ShouldBeTrue();

        var report = new ExtensionVerifyReport("demo", [result]);
        VerifyExtensionCommand.ExitCodeOf(report, strict: true).ShouldEqual(ExitCodes.Success);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(VerifyExtensionCommand.Describe(report, true), OutputFormatter.JsonSerializerOptions));
        json.RootElement.GetProperty("checks")[0].GetProperty("diagnostics")[0].GetProperty("severity").GetString().ShouldEqual("info");
    }

    [Theory]
    [InlineData("name", true)]
    [InlineData("version", true)]
    [InlineData("protocol", false)]
    [InlineData("handler", false)]
    [InlineData("unhealthy", true)]
    [InlineData("unspecified", true)]
    async Task should_fail_if_the_running_backend_does_not_pass(string problem, bool expectsHealth)
    {
        await using var backend = new given.test_backend();
        var describe = backend.Service.DescribeReply;
        backend.Service.DescribeReply = async context =>
        {
            if (problem == "handler") throw new RpcException(new Status(StatusCode.Internal, "backend failed"));
            var response = await describe(context);
            if (problem == "name") response.Name = "Other";
            if (problem == "version") response.Version = "2.2.0";
            if (problem == "protocol") response.ProtocolVersion.Major = 2;
            return response;
        };
        if (problem == "unhealthy") backend.Service.HealthStatus = HealthResponse.Types.Status.NotServing;
        if (problem == "unspecified") backend.Service.HealthStatus = HealthResponse.Types.Status.Unspecified;
        await backend.Start();

        AssertFailed(await Run(backend.Address, new ExtensionVerifyOptions { PackageVersion = "2.1.0" }));
        backend.Service.HealthAfterDescribe.ShouldEqual(expectsHealth);
    }

    [Fact]
    async Task should_fail_when_no_backend_is_listening()
    {
        Uri address;
        await using (var backend = new given.test_backend())
        {
            await backend.Start();
            address = backend.Address;
        }

        AssertFailed(await Run(address));
    }

    [Fact]
    async Task should_fail_when_the_backend_exceeds_the_deadline()
    {
        await using var backend = new given.test_backend();
        backend.Service.DescribeReply = Stall;
        await backend.Start();
        var check = new BackendRuntimeCheck(backend.Address, TimeSpan.FromSeconds(1));
        AssertFailed(await check.Run(_contract, string.Empty, new(), TestContext.Current.CancellationToken));
    }

    [Fact]
    async Task should_propagate_cancellation_during_the_handshake()
    {
        await using var backend = new given.test_backend();
        backend.Service.DescribeReply = Stall;
        await backend.Start();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var check = new BackendRuntimeCheck(backend.Address, TimeSpan.FromSeconds(15));
        var pending = check.Run(_contract, string.Empty, new(), cancellation.Token);
        await backend.Service.Received.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellation.Token);
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    static Task<VerifyCheckResult> Run(Uri address, ExtensionVerifyOptions? options = null) =>
        new BackendRuntimeCheck(address, TimeSpan.FromSeconds(10)).Run(_contract, string.Empty, options ?? new(), TestContext.Current.CancellationToken);

    static async Task<DescribeResponse> Stall(ServerCallContext context)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, context.CancellationToken);
        return new();
    }

    static void AssertFailed(VerifyCheckResult result)
    {
        result.Status.ShouldEqual(VerifyStatus.Failed);
        result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == "EXTV070" && diagnostic.Severity == VerifySeverity.Error);
    }
}
