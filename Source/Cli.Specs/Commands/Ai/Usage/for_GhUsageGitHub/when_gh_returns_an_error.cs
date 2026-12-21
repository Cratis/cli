// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai.Testing;

namespace Cratis.Cli.Commands.Ai.Usage.for_GhUsageGitHub;

public class when_gh_returns_an_error : Specification
{
    [Fact]
    async Task should_not_disclose_stderr()
    {
        const string privateDetails = "synthetic credential at /private/location";
        var process = Substitute.For<IAiTestProcess>();
        process.Run(Arg.Any<AiTestProcessRequest>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new AiTestProcessResult("completed", 1, privateDetails, StandardError: privateDetails));

        var exception = await Assert.ThrowsAsync<AiGitHubUnavailable>(() => new GhUsageGitHub(process, TimeSpan.FromSeconds(1))
            .PullRequest(new("Example/Widgets", 10), TestContext.Current.CancellationToken));
        exception.Message.Contains(privateDetails, StringComparison.Ordinal).ShouldBeFalse();
    }
}
