// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.for_DirectMcpBridge;

public class when_forwarding_a_request_without_a_pinned_organization : given.a_bridge
{
    async Task Because()
    {
        _direct.Answer(() => Json("{\"jsonrpc\":\"2.0\",\"id\":2,\"result\":{\"tools\":[]}}"));
        using var http = new HttpClient(_direct);
        using var bridge = new DirectMcpBridge(http, _tokens, DirectTarget.Create("https://direct.example", null), _issuer, TextWriter.Synchronized(_log));
        await bridge.Run(new StringReader(ListTools + "\n"), _output, CancellationToken.None);
    }

    [Fact] void should_leave_the_organization_to_direct() => _direct.Requests.Single().Organization.ShouldBeNull();
}
