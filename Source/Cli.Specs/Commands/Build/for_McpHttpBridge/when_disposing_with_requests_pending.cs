// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Cli.Commands.Build.for_McpHttpBridge;

public class when_disposing_with_requests_pending : given.a_bridged_server
{
    HttpStatusCode _pending;
    bool _disposed;

    async Task Because()
    {
        var bridge = StartScripted("while read line; do :; done", new BridgeRequestBodies());
        var tool = Describe(bridge);
        var pending = Post(tool, ListRequest, tool.BearerToken);
        await WaitUntilRequestReachesTheServer(bridge);
        await bridge.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(20));
        _disposed = true;
        _pending = (await Promptly(pending)).StatusCode;
    }

    static async Task WaitUntilRequestReachesTheServer(McpHttpBridge bridge)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!bridge.HasPendingRequests) await Task.Delay(5, deadline.Token);
    }

    [Fact] void should_return() => _disposed.ShouldBeTrue();
    [Fact] void should_fail_the_pending_request() => _pending.ShouldEqual(HttpStatusCode.BadGateway);
}
