// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Affected;

namespace Cratis.Cli.Commands.Affected.for_SpecHangWatchdog.when_a_class_is_waiting_for_its_first_test;

public class and_its_first_test_is_queued_while_the_assembly_makes_progress : given.a_watchdog_with_a_waiting_and_a_working_class
{
    string? _failureWhileQueued;
    string? _failureWhenRunning;
    string? _failureWhenStuck;

    void Because()
    {
        var reporter = new XunitV3Reporter("Specs.dll", _watchdog, _ => { }, _ => { });
        reporter.Consume("{\"$type\":\"test-starting\",\"TestClassUniqueID\":\"waiting\",\"TestUniqueID\":\"queued\",\"TestDisplayName\":\"WaitingSpecs.QueuedTest\"}");
        _clock.Advance(TimeSpan.FromMinutes(4));
        _watchdog.TestStarted("working", "working-test", "WorkingSpecs.Test");
        _clock.Advance(TimeSpan.FromMinutes(2));
        _failureWhileQueued = _watchdog.Check().Failure;

        reporter.Consume("{\"$type\":\"test-class-construction-starting\",\"TestClassUniqueID\":\"waiting\",\"TestUniqueID\":\"queued\"}");
        _clock.Advance(TimeSpan.FromMinutes(4));
        _watchdog.TestFinished("working", "working-test");
        _failureWhenRunning = _watchdog.Check().Failure;

        _clock.Advance(TimeSpan.FromMinutes(1));
        _failureWhenStuck = _watchdog.Check().Failure;
    }

    [Fact] void should_not_stop_while_the_test_is_queued() => _failureWhileQueued.ShouldBeNull();
    [Fact] void should_give_the_running_test_the_full_limit() => _failureWhenRunning.ShouldBeNull();
    [Fact] void should_stop_when_the_running_test_is_stuck() => _failureWhenStuck.ShouldContain("WaitingSpecs.QueuedTest");
}
