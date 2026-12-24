// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Affected;

namespace Cratis.Cli.Commands.Affected.for_SpecHangWatchdog.given;

public class a_watchdog_with_a_waiting_and_a_working_class : Specification
{
    private protected ManualClock _clock = null!;
    private protected SpecHangWatchdog _watchdog = null!;

    void Establish()
    {
        _clock = new();
        _watchdog = new("Specs.csproj", new(TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(5)), _clock);
        _watchdog.ClassStarted("waiting", "WaitingSpecs");
        _watchdog.ClassStarted("working", "WorkingSpecs");
    }
}
