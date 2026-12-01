// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Cli.Commands.Build.for_McpHttpBridge;

public class when_the_server_does_not_answer : given.a_bridged_server
{
    HttpStatusCode _first;
    HttpStatusCode _again;

    async Task Because()
    {
        await using var bridge = StartScripted("while read line; do :; done", new BridgeRequestBodies(responseDeadline: TimeSpan.FromMilliseconds(300)));
        var tool = Describe(bridge);
        _first = (await Promptly(Post(tool, ListRequest, tool.BearerToken))).StatusCode;

        // The same id again is only accepted if the timed out request left nothing registered.
        _again = (await Promptly(Post(tool, ListRequest, tool.BearerToken))).StatusCode;
    }

    [Fact] void should_time_out_at_the_deadline() => _first.ShouldEqual(HttpStatusCode.GatewayTimeout);
    [Fact] void should_leave_no_waiter_behind() => _again.ShouldEqual(HttpStatusCode.GatewayTimeout);
}
