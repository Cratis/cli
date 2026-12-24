// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Affected.for_AffectedRunSettings;

public class when_validating_watchdog_options : Specification
{
    [Fact] void should_accept_defaults() => new AffectedRunSettings().Validate().Successful.ShouldBeTrue();

    [Theory]
    [InlineData(0, 300)]
    [InlineData(-1, 300)]
    [InlineData(120, 0)]
    [InlineData(120, -1)]
    [InlineData(120, 120)]
    [InlineData(120, 119)]
    void should_refuse_invalid_limits(int warning, int timeout) =>
        new AffectedRunSettings { SpecHangWarnSeconds = warning, SpecHangTimeoutSeconds = timeout }.Validate().Successful.ShouldBeFalse();
}
