// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Affected.for_SpecHangWatchdog.when_a_class_is_waiting_for_its_first_test;

public class and_its_first_test_gets_stuck_while_the_assembly_makes_progress : given.a_watchdog_with_a_waiting_and_a_working_class
{
    string? _failure;

    void Because()
    {
        _watchdog.TestStarted("waiting", "stuck-test", "WaitingSpecs.StuckTest");
        _watchdog.TestRunning("waiting", "stuck-test");
        _clock.Advance(TimeSpan.FromMinutes(4));
        _watchdog.TestStarted("working", "working-test", "WorkingSpecs.Test");
        _clock.Advance(TimeSpan.FromMinutes(2));
        _failure = _watchdog.Check().Failure;
    }

    [Fact] void should_stop_and_name_the_stuck_test() => _failure.ShouldContain("WaitingSpecs.StuckTest");
}
