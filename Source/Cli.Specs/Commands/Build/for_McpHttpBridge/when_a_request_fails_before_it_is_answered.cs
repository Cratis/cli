// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Cli.Commands.Build.for_McpHttpBridge;

public class when_a_request_fails_before_it_is_answered : given.a_bridged_server
{
    HttpStatusCode _failed;
    HttpStatusCode _later;

    async Task Because()
    {
        // The batch repeats an id, so it fails after its first request is registered and written.
        _failed = (await Promptly(Post($"[{ListRequest},{ListRequest}]", _described.BearerToken))).StatusCode;
        _later = (await Promptly(Post(ListRequest, _described.BearerToken))).StatusCode;
    }

    [Fact] void should_fail_the_batch() => _failed.ShouldEqual(HttpStatusCode.BadGateway);
    [Fact] void should_still_serve_a_later_request_with_the_same_id() => _later.ShouldEqual(HttpStatusCode.OK);
}
