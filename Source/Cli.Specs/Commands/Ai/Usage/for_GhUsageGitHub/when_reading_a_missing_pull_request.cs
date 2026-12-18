// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai.Testing;

namespace Cratis.Cli.Commands.Ai.Usage.for_GhUsageGitHub;

public class when_reading_a_missing_pull_request : Specification
{
    AiGitHubPullRequest _pullRequest;

    async Task Because()
    {
        var process = Substitute.For<IAiTestProcess>();
        process.Run(Arg.Any<AiTestProcessRequest>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new AiTestProcessResult("completed", 1, string.Empty, StandardError: "gh: Not Found (HTTP 404)"));
        _pullRequest = await new GhUsageGitHub(process, TimeSpan.FromSeconds(1))
            .PullRequest(new("Example/Widgets", 10), TestContext.Current.CancellationToken);
    }

    [Fact] void should_return_null_for_a_missing_pull_request() => _pullRequest.ShouldBeNull();
}
