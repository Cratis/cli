// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Cli.Commands.Build.for_McpHttpBridge;

public class when_the_server_does_not_read : given.a_bridged_server
{
    HttpStatusCode _blocked;
    HttpStatusCode _later;

    async Task Because()
    {
        // A message far larger than a pipe holds can never be written to a server that does not read.
        await using var bridge = StartScripted("exec sleep 60", new BridgeRequestBodies(writeDeadline: TimeSpan.FromMilliseconds(300)));
        var tool = Describe(bridge);
        var large = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"text\":\"" + new string('x', 2_000_000) + "\"}}";
        _blocked = (await Promptly(Post(tool, large, tool.BearerToken))).StatusCode;
        _later = (await Promptly(Post(tool, ListRequest, tool.BearerToken))).StatusCode;
    }

    [Fact] void should_time_out_the_write() => _blocked.ShouldEqual(HttpStatusCode.GatewayTimeout);
    [Fact] void should_fail_a_later_request_without_waiting() => _later.ShouldEqual(HttpStatusCode.BadGateway);
}
