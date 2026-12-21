// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai.Testing;

namespace Cratis.Cli.Commands.Ai.Usage.for_GhUsageGitHub;

public class when_gh_is_skipped : Specification
{
    [Fact]
    async Task should_report_gh_as_unavailable_when_skipped()
    {
        var process = Substitute.For<IAiTestProcess>();
        process.Run(Arg.Any<AiTestProcessRequest>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new AiTestProcessResult("skipped", null, string.Empty));

        await Assert.ThrowsAsync<AiGitHubUnavailable>(() => new GhUsageGitHub(process, TimeSpan.FromSeconds(1))
            .PullRequest(new("Example/Widgets", 10), TestContext.Current.CancellationToken));
    }
}
