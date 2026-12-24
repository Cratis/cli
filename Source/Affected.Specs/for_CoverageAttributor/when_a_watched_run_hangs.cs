// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Affected.Fixtures;

namespace Cratis.Affected.for_CoverageAttributor;

public class when_a_watched_run_hangs : Specification
{
    TemporaryRepository _repository;
    FakeTestRunner _runner;
    bool _allPassed;
    IReadOnlyList<string> _started;

    void Establish()
    {
        _repository = new TemporaryRepository();
        _repository.Write("A.Specs/A.Specs.csproj", "<Project />");
        _runner = new FakeTestRunner(["A.First", "A.Second", "A.Third"]) { WatchedResults = new([new(0, false), new(125, true), new(0, false)]) };
    }

    async Task Because()
    {
        var commit = _repository.Commit("Specs");
        var project = new ProjectDefinition("A.Specs/A.Specs.csproj", [], [], true, false, []);
        (_, _allPassed) = await new CoverageAttributor(_runner, _repository.Repository).AttributeAsync(
            new("A.Specs/A.Specs.csproj", "/nowhere/A.Specs.dll"), project, commit, UnitGranularity.Class, AttributionGroup.Unit, 0, Path.Combine(_repository.Root, "work"), 0, CancellationToken.None);
        _started = _runner.WatchedRuns[0].Wrap(["dotnet", "A.Specs.dll"]);
    }

    [Fact] void should_not_accept_the_coverage() => _allPassed.ShouldBeFalse();
    [Fact] void should_neither_retry_the_run_nor_start_the_rest() => _runner.WatchedRuns.Count.ShouldEqual(2);
    [Fact] void should_start_the_tests_through_the_collector() => (_started[0], _started[^1]).ShouldEqual(("dotnet-coverage", "dotnet A.Specs.dll"));

    void Destroy() => _repository.Dispose();
}
