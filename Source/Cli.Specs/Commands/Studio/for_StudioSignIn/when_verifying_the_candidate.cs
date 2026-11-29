// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Studio.given;

namespace Cratis.Cli.Commands.Studio.for_StudioSignIn;

public class when_verifying_the_candidate
{
    [Theory]
    [InlineData("wrong id")]
    [InlineData("missing organization")]
    [InlineData("wrong organization")]
    [InlineData("oversized")]
    [InlineData("stalled")]
    [InlineData("matching")]
    public async Task should_publish_only_a_bounded_correlated_confirmation(string scenario)
    {
        var count = 0;
        var server = new an_oauth_server(_ => ++count switch
        {
            1 => an_oauth_server.Json("""{"jsonrpc":"2.0","id":1,"result":{"protocolVersion":"2025-06-18"}}"""),
            2 => new HttpResponseMessage(HttpStatusCode.Accepted),
            _ => Answer(scenario)
        });
        using var http = new HttpClient(server);
        var binding = an_oauth_server.Binding;
        var client = new StudioMcpClient(http, new Uri(binding.Resource), (_, _) => Task.FromResult("fake-access")) { ResponseLimit = 512, Deadline = TimeSpan.FromSeconds(1) };
        var published = false;
        var error = await Catch.Exception(() => StudioSignIn.VerifyThenPublish(client, binding, Publish, CancellationToken.None));
        published.ShouldEqual(scenario == "matching");
        if (published) error.ShouldBeNull();
        else error.ShouldNotBeNull();
        count.ShouldEqual(3);

        Task Publish()
        {
            published = true;
            return Task.CompletedTask;
        }
    }

    static HttpResponseMessage Answer(string scenario)
    {
        if (scenario == "stalled") return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StalledBody() };
        var org = new JsonObject();
        if (scenario != "missing organization") org["organization"] = scenario == "wrong organization" ? "other" : "org";
        if (scenario == "oversized") org["padding"] = new string('x', 1024);
        return an_oauth_server.Json(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = scenario == "wrong id" ? 1 : 2, ["result"] = new JsonObject { ["structuredContent"] = org } }.ToJsonString());
    }

    sealed class StalledBody : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => throw new InvalidOperationException();
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken) => Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
