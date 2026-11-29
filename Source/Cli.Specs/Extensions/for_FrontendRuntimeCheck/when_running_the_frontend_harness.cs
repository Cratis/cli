// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Extensions.Verification;
using Cratis.Cli.Extensions.Verification.Frontend;
using Cratis.Screenplay.Extensions;

namespace Cratis.Cli.Extensions.for_FrontendRuntimeCheck;

public class when_running_the_frontend_harness : Cratis.Cli.Extensions.given.a_valid_package
{
    const string Valid = "CRATIS_EXTENSION_VERIFY {\"version\":1,\"problems\":[]}";
    static readonly NodeResult _supportedNode = new(0, "v26.0.0");

    [Theory]
    [InlineData(null, "")]
    [InlineData(0, "v20.19.0")]
    [InlineData(0, "v22.22.1")]
    [InlineData(0, "v24.14.9")]
    async Task should_skip_if_node_cannot_run_the_harness(int? exit, string version)
    {
        var runner = new given.delegating_node_runner(new(exit, version));
        var result = await RunCheck(runner, token: TestContext.Current.CancellationToken);
        result.Status.ShouldEqual(VerifyStatus.Skipped);
        result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == "EXTV060" && diagnostic.Severity == VerifySeverity.Warning);
        Directory.Exists(runner.Workspace).ShouldBeFalse();
    }

    [Theory]
    [InlineData(0, "noise\n" + Valid + "\nmore noise", false, VerifyStatus.Passed)]
    [InlineData(1, Valid, false, VerifyStatus.Failed)]
    [InlineData(0, Valid, true, VerifyStatus.Failed)]
    [InlineData(0, Valid + "\n" + Valid, false, VerifyStatus.Failed)]
    [InlineData(0, "noise", false, VerifyStatus.Failed)]
    [InlineData(0, "CRATIS_EXTENSION_VERIFY {", false, VerifyStatus.Failed)]
    [InlineData(0, "CRATIS_EXTENSION_VERIFY {\"version\":2,\"problems\":[]}", false, VerifyStatus.Failed)]
    [InlineData(0, "CRATIS_EXTENSION_VERIFY {\"version\":1,\"problems\":[{}]}", false, VerifyStatus.Failed)]
    [InlineData(0, "CRATIS_EXTENSION_VERIFY {\"version\":1,\"problems\":[\"mismatch\"]}", false, VerifyStatus.Failed)]
    async Task should_require_a_single_valid_result_from_a_successful_process(int exit, string output, bool truncated, VerifyStatus expected)
    {
        var runner = new given.delegating_node_runner(_supportedNode, _ => Task.FromResult(new NodeResult(exit, output, truncated)));
        (await RunCheck(runner, token: TestContext.Current.CancellationToken)).Status.ShouldEqual(expected);
        Directory.Exists(runner.Workspace).ShouldBeFalse();
    }

    [Theory]
    [InlineData("../index.js")]
    [InlineData("frontend/unbuilt.js")]
    [InlineData("/index.js")]
    async Task should_fail_before_running_node_if_the_entry_is_not_shipped_in_the_package(string entry)
    {
        var runner = new given.delegating_node_runner(_supportedNode);
        (await RunCheck(runner, entry: entry, token: TestContext.Current.CancellationToken)).Status.ShouldEqual(VerifyStatus.Failed);
        runner.Workspace.ShouldBeNull();
    }

    [Fact]
    async Task should_fail_before_running_node_if_a_shipped_file_is_a_symbolic_link()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating symbolic links on Windows requires elevated privileges.");
        File.CreateSymbolicLink(Path.Combine(Folder, "frontend", "link.js"), Path.Combine(Folder, "frontend", "index.js"));
        var runner = new given.delegating_node_runner(_supportedNode);
        (await RunCheck(runner, token: TestContext.Current.CancellationToken)).Status.ShouldEqual(VerifyStatus.Failed);
        runner.Workspace.ShouldBeNull();
    }

    [Fact]
    async Task should_report_a_timeout_and_remove_the_workspace()
    {
        var runner = new given.delegating_node_runner(_supportedNode, async token =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new(0, Valid);
        });
        (await RunCheck(runner, timeout: TimeSpan.FromSeconds(1), token: TestContext.Current.CancellationToken)).Status.ShouldEqual(VerifyStatus.Failed);
        Directory.Exists(runner.Workspace).ShouldBeFalse();
    }

    [Fact]
    async Task should_propagate_caller_cancellation_and_remove_the_workspace()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var runner = new given.delegating_node_runner(_supportedNode, async token =>
        {
            await cancellation.CancelAsync();
            token.ThrowIfCancellationRequested();
            return new(0, Valid);
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunCheck(runner, token: cancellation.Token));
        Directory.Exists(runner.Workspace).ShouldBeFalse();
    }

    Task<VerifyCheckResult> RunCheck(INodeRunner runner, TimeSpan? timeout = null, string entry = "frontend/index.js", CancellationToken token = default) =>
        new FrontendRuntimeCheck(runner, new given.unused_harness(), timeout ?? TimeSpan.FromSeconds(15))
            .Run(new ExtensionContract("Demo", default!) { Frontend = entry }, Folder, token);
}
