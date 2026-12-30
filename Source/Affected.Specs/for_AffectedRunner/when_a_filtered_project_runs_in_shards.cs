// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Affected.Fixtures;

namespace Cratis.Affected.for_AffectedRunner;

public class when_a_filtered_project_runs_in_shards : Specification
{
    const int Count = 4;
    const string Project = "Source/A.Specs/A.Specs.csproj";
    static readonly IReadOnlyList<string> _filter = ["-filter", "/*/A.Orders/when_placing/*"];
    List<IReadOnlyList<IReadOnlyList<string>>> _runsByShard;

    async Task Because()
    {
        var selection = new ProjectSelection(Project, SelectionMode.Filtered, [new SelectionEntry("A.Orders.when_placing", false)], 1, 2, ["test"]);
        var report = new SelectionReport(PlanMode.PullRequest, SelectionLevel.Test, "base", "head", false, [], [], [new ProjectPlan(selection, [_filter])]);
        _runsByShard = [];
        for (var index = 1; index <= Count; index++)
        {
            var runner = new FakeTestRunner(["A.Orders.when_placing", "A.Orders.when_cancelling"]);
            await new AffectedRunner(runner, new Shard(index, Count)).RunAsync(report, Path.Combine(Path.GetTempPath(), "affected-runner-spec"));
            _runsByShard.Add([.. runner.RunArguments]);
        }
    }

    [Fact] void should_run_the_project_in_exactly_one_shard() => _runsByShard.Count(runs => runs.Count > 0).ShouldEqual(1);
    [Fact] void should_run_it_with_the_filter_of_its_selection() => _runsByShard.Single(runs => runs.Count > 0).Single().SequenceEqual(_filter).ShouldBeTrue();
}
