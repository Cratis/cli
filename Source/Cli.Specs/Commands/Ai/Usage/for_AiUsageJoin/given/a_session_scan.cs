// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai.Usage.for_AiUsageJoin.given;

public class a_session_scan : Specification
{
    private protected const string Repo = "Example/Widgets";
    private protected const string Issue = Repo + "#1";
    private protected const string PullRequest = Repo + "#10";
    private protected const string SecondPullRequest = Repo + "#20";
    private protected const string Head = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private protected const string Merge = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private protected IAiUsageGitHub? _gitHub;
    private protected AiUsageJoinResult _result;
    private protected readonly DateTimeOffset _created = new(2026, 10, 19, 9, 0, 0, TimeSpan.Zero);

    void Establish()
    {
        _gitHub = Substitute.For<IAiUsageGitHub>();
        _gitHub.WorkflowRuns(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AiGitHubWorkflowRun>>([]));
    }

    private protected static AiSessionRecord Session(
        string id,
        decimal cost,
        string[] issues,
        string[] pullRequests,
        string? parentId = null,
        decimal nestedCost = 0m) =>
        new(
            id,
            parentId,
            "pi",
            "l235",
            "~/private-location",
            null,
            null,
            new Dictionary<string, decimal> { ["synthetic-model"] = cost },
            nestedCost,
            [],
            [],
            0,
            0,
            0,
            issues,
            pullRequests,
            0);

    private protected void GivenMergedPullRequest(string pullRequest, params AiGitHubWorkflowRun[] runs)
    {
        var reference = AiPullRequestReference.Parse(pullRequest)!;
        _gitHub.PullRequest(reference, Arg.Any<CancellationToken>())
            .Returns(new AiGitHubPullRequest(reference, Head, Merge, "closed", _created, _created.AddHours(1)));
        _gitHub.WorkflowRuns(reference.Repository, Head, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AiGitHubWorkflowRun>>(runs));
    }

    private protected async Task Join(params AiSessionRecord[] sessions) =>
        _result = await AiUsageJoin.Join(new(sessions, sessions.Length, 0, 0, 0, 0), _gitHub, TestContext.Current.CancellationToken);
}
