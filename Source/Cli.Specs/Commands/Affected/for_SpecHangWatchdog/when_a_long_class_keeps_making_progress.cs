// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Affected;
using Cratis.Cli.Commands.Affected.for_SpecHangWatchdog.given;

namespace Cratis.Cli.Commands.Affected.for_SpecHangWatchdog;

public class when_a_long_class_keeps_making_progress : Specification
{
    readonly ManualClock _clock = new();
    readonly List<string?> _failures = [];
    readonly List<string> _warnings = [];
    SpecHangWatchdog _watchdog = null!;

    void Establish() => _watchdog = new("Specs.csproj", new(TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(5)), _clock);

    void Because()
    {
        _watchdog.ClassStarted("class", "LongSpecs");
        AdvanceAndCheck(3);
        _watchdog.TestStarted("class", "first", "LongSpecs.First");
        AdvanceAndCheck(3);
        _watchdog.TestFinished("class", "first");
        AdvanceAndCheck(3);
        _watchdog.ClassFinished("class");
        AdvanceAndCheck(10);
    }

    [Fact] void should_not_stop_the_run() => _failures.TrueForAll(failure => failure is null).ShouldBeTrue();
    [Fact] void should_warn_once_for_the_class() => _warnings.Count.ShouldEqual(1);
    [Fact] void should_name_the_warned_class() => _warnings.Single().ShouldContain("LongSpecs");

    void AdvanceAndCheck(int minutes)
    {
        _clock.Advance(TimeSpan.FromMinutes(minutes));
        var (warnings, failure) = _watchdog.Check();
        _warnings.AddRange(warnings);
        _failures.Add(failure);
    }
}
