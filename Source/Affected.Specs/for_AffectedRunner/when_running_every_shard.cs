// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Affected.Fixtures;

namespace Cratis.Affected.for_AffectedRunner;

public class when_running_every_shard : Specification
{
    const int Count = 3;
    const string Project = "Source/A.Specs/A.Specs.csproj";
    string[] _classes;
    List<string[]> _runByShard;
    int[] _exitCodes;

    void Establish() => _classes = [.. Enumerable.Range(0, 60).Select(index => $"A.Orders.for_Order{index % 7}.when_changing_{index}")];

    async Task Because()
    {
        var report = new SelectionReport(PlanMode.PullRequest, SelectionLevel.Project, "base", "head", false, [], [], [new ProjectPlan(ProjectSelection.RunAll(Project, "test"), [])]);
        _runByShard = [];
        var exitCodes = new List<int>();
        for (var index = 1; index <= Count; index++)
        {
            var runner = new FakeTestRunner(_classes);
            exitCodes.Add(await new AffectedRunner(runner, new Shard(index, Count)).RunAsync(report, Path.Combine(Path.GetTempPath(), "affected-runner-spec")));
            _runByShard.Add([.. runner.UnitsRun]);
        }

        _exitCodes = [.. exitCodes];
    }

    [Fact] void should_pass_in_every_shard() => _exitCodes.All(code => code == 0).ShouldBeTrue();
    [Fact] void should_run_every_class_exactly_once() => _runByShard.SelectMany(classes => classes).Order(StringComparer.Ordinal).SequenceEqual(_classes.Order(StringComparer.Ordinal)).ShouldBeTrue();
    [Fact] void should_run_part_of_the_project_in_every_shard() => _runByShard.TrueForAll(classes => classes.Length > 0 && classes.Length < 60).ShouldBeTrue();
}
