// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Affected.Fixtures;

namespace Cratis.Affected.for_AffectedRunner;

public class when_a_project_cannot_be_split_exactly : Specification
{
    const int Count = 4;
    const string Project = "Source/A.Specs/A.Specs.csproj";
    List<IReadOnlyList<IReadOnlyList<string>>> _runsByShard;

    async Task Because()
    {
        string[] classes = [.. Enumerable.Range(0, 40).Select(index => $"A.Orders.when_changing_{index}")];
        var report = new SelectionReport(PlanMode.PullRequest, SelectionLevel.Project, "base", "head", false, [], [], [new ProjectPlan(ProjectSelection.RunAll(Project, "test"), [])]);
        _runsByShard = [];
        for (var index = 1; index <= Count; index++)
        {
            // The listing of a filter returns a class the filter was not built for, as a runner with other filter semantics would.
            var runner = new FakeTestRunner(classes, matchWrongly: true);
            await new AffectedRunner(runner, new Shard(index, Count)).RunAsync(report, Path.Combine(Path.GetTempPath(), "affected-runner-spec"));
            _runsByShard.Add([.. runner.RunArguments]);
        }
    }

    [Fact] void should_run_the_project_in_exactly_one_shard() => _runsByShard.Count(runs => runs.Count > 0).ShouldEqual(1);
    [Fact] void should_run_it_whole_there() => _runsByShard.Single(runs => runs.Count > 0).Single().Count.ShouldEqual(0);
}
