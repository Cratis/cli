// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Cli.Commands.Build.for_McpHttpBridge;

public class when_the_server_stops : given.a_bridged_server
{
    HttpStatusCode _inFlight;
    HttpStatusCode _later;

    async Task Because()
    {
        // The server takes one request, then exits without answering it.
        await using var bridge = StartScripted("read line", new BridgeRequestBodies());
        var tool = Describe(bridge);
        _inFlight = (await Promptly(Post(tool, ListRequest, tool.BearerToken))).StatusCode;
        _later = (await Promptly(Post(tool, ListRequest, tool.BearerToken))).StatusCode;
    }

    [Fact] void should_fail_the_request_in_flight() => _inFlight.ShouldEqual(HttpStatusCode.BadGateway);
    [Fact] void should_fail_a_later_request_without_waiting() => _later.ShouldEqual(HttpStatusCode.BadGateway);
}
