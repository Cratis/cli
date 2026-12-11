// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Affected.for_CoverageAttributor;

public class when_limiting_filter_length : Specification
{
    const int UnitLength = 10;
    const int MaxLength = 35;

    static readonly IReadOnlyList<string> _largeNamespace = [.. Enumerable.Range(0, 10).Select(index => $"Cratis.A.for_Large.when_{index}")];
    static readonly IReadOnlyList<string> _smallNamespace = ["Cratis.A.for_Small.when_a"];
    static readonly IReadOnlyList<string> _oversizedUnit = ["Cratis.A.for_Huge.when_a"];

    IReadOnlyList<IReadOnlyList<string>> _runs;
    IReadOnlyList<IReadOnlyList<string>> _unlimited;

    static int LengthOf(string unit) => unit == _oversizedUnit[0] ? MaxLength * 2 : UnitLength;

    void Because()
    {
        IReadOnlyList<IReadOnlyList<string>> groups = [_largeNamespace, _smallNamespace, _oversizedUnit];
        _runs = CoverageAttributor.LimitFilterLength(groups, LengthOf, MaxLength);
        _unlimited = CoverageAttributor.LimitFilterLength(groups, LengthOf, 0);
    }

    [Fact] void should_split_an_oversized_namespace_into_runs_within_the_limit() => _runs.Take(4).All(run => run.Sum(LengthOf) <= MaxLength).ShouldBeTrue();
    [Fact] void should_split_the_oversized_namespace_into_four_runs() => _runs.Take(4).SelectMany(run => run).ShouldEqual(_largeNamespace);
    [Fact] void should_keep_a_namespace_within_the_limit_in_one_run() => _runs[4].ShouldEqual(_smallNamespace);
    [Fact] void should_still_run_a_unit_that_alone_exceeds_the_limit() => _runs[5].ShouldEqual(_oversizedUnit);
    [Fact] void should_keep_every_unit_in_exactly_one_run() => _runs.Count.ShouldEqual(6);
    [Fact] void should_not_split_without_a_limit() => _unlimited.Count.ShouldEqual(3);
}
