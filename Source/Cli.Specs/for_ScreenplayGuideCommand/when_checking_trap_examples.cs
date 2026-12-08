// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ScreenplayGuideCommand;

public class when_checking_trap_examples : given.the_guide
{
    readonly List<string> _mismatches = [];
    int _traps;

    async Task Because()
    {
        foreach (var fence in Expectations)
        {
            _traps++;
            var codes = await Validate(fence.Body);
            if (!codes.SequenceEqual(fence.ExpectedCodes.Order(StringComparer.Ordinal))) _mismatches.Add($"expected [{fence.Marker}] but got [{string.Join(", ", codes)}]");
        }
    }

    [Fact] void should_show_traps() => _traps.ShouldBeGreaterThan(0);
    [Fact] void should_produce_exactly_the_codes_each_trap_names() => _mismatches.ShouldBeEmpty();
}
