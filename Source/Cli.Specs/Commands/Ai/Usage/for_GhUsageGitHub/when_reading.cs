// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai.Testing;

namespace Cratis.Cli.Commands.Ai.Usage.for_GhUsageGitHub;

public class when_reading : Specification
{
    const string Repo = "Example/Widgets";
    const string Head = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    IAiTestProcess _process;
    AiTestProcessRequest[] _requests;
    IReadOnlyList<AiGitHubWorkflowRun> _runs;

    void Establish()
    {
        _process = Substitute.For<IAiTestProcess>();
        _process.Run(Arg.Any<AiTestProcessRequest>(), _timeout, Arg.Any<CancellationToken>()).Returns(call =>
        {
            var arguments = call.Arg<AiTestProcessRequest>().Arguments;
            var output = arguments.Any(argument => argument.Contains("head_sha=", StringComparison.Ordinal))
                ? """
                  {"id":12,"name":"build","conclusion":"success"}
                  {"id":30,"name":"test","conclusion":"failure"}
                  """
                : """
                  {"name":"job","conclusion":"success","created_at":"2026-10-19T09:00:00Z","started_at":"2026-10-19T09:00:15Z","completed_at":"2026-10-19T09:01:00Z"}
                  """;
            return new AiTestProcessResult("completed", 0, output);
        });
    }

    async Task Because()
    {
        _runs = await new GhUsageGitHub(_process, _timeout).WorkflowRuns(Repo, Head, TestContext.Current.CancellationToken);
        _requests = [.. _process.ReceivedCalls().Select(call => (AiTestProcessRequest)call.GetArguments()[0])];
    }

    [Fact] void should_only_issue_get_requests()
    {
        string[] forbidden = ["-X", "--method", "-f", "-F", "--field", "--raw-field", "--input"];
        _requests.All(request => request.Executable == "gh" && request.Arguments[0] == "api" && !request.Arguments.Intersect(forbidden).Any()).ShouldBeTrue();
    }

    [Fact] void should_query_workflow_runs_by_head_sha() => _requests[0].Arguments.Contains($"repos/{Repo}/actions/runs?head_sha={Head}&per_page=100").ShouldBeTrue();
    [Fact] void should_read_jobs_for_all_paginated_runs() => _runs.Select(run => (run.Id, run.Jobs.Single().StartedAt?.Second)).SequenceEqual([(12L, (int?)15), (30L, (int?)15)]).ShouldBeTrue();
}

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
