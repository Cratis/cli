// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai.Testing;

namespace Cratis.Cli.Commands.Ai.Usage.for_GhUsageGitHub;

public class when_gh_output_is_truncated : Specification
{
    [Fact]
    async Task should_treat_truncated_output_as_unavailable()
    {
        var process = Substitute.For<IAiTestProcess>();
        process.Run(Arg.Any<AiTestProcessRequest>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new AiTestProcessResult("completed", 0, new string('\n', AiTestStreamCapture.Limit)));

        await Assert.ThrowsAsync<AiGitHubUnavailable>(() => new GhUsageGitHub(process, TimeSpan.FromSeconds(1))
            .WorkflowRuns("Example/Widgets", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", TestContext.Current.CancellationToken));
    }
}
