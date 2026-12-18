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
                ? """{"id":12,"name":"build","conclusion":"success"}""" + "\n" +
                  """{"id":30,"name":"test","conclusion":"failure"}"""
                : """{"name":"job","conclusion":"success","created_at":"2026-10-19T09:00:00Z","started_at":"2026-10-19T09:00:15Z","completed_at":"2026-10-19T09:01:00Z"}""";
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
    [Fact] void should_read_jobs_for_all_paginated_runs() => _runs.Select(run => (run.Id, run.Jobs.Single().StartedAt?.Second)).SequenceEqual([(12L, 15), (30L, 15)]).ShouldBeTrue();
}
