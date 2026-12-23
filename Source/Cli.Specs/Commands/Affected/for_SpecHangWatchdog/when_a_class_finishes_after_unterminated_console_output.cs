// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Affected;
using Cratis.Cli.Commands.Affected.for_SpecHangWatchdog.given;

namespace Cratis.Cli.Commands.Affected.for_SpecHangWatchdog;

public class when_a_class_finishes_after_unterminated_console_output : Specification
{
    readonly List<string> _output = [];
    string? _failure;

    void Because()
    {
        var clock = new ManualClock();
        var watchdog = new SpecHangWatchdog("Specs.csproj", new(TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(5)), clock);
        var reporter = new XunitV3Reporter("Specs.dll", watchdog, _output.Add, _ => { });
        reporter.Consume("\u001b[37m{\"$type\":\"test-class-starting\",\"TestClassUniqueID\":\"class\",\"TestClassName\":\"FixtureSpecs\"}");
        reporter.Consume("Direct output\u001b[0m\u001b[37m{\"$type\":\"test-class-finished\",\"TestClassUniqueID\":\"class\"}\u001b[0m");
        clock.Advance(TimeSpan.FromMinutes(6));
        _failure = watchdog.Check().Failure;
    }

    [Fact] void should_forward_only_the_console_output() => _output.Single().ShouldEqual("Direct output");
    [Fact] void should_not_time_out_the_finished_class() => _failure.ShouldBeNull();
}
