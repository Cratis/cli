// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunCommand.when_validating_settings;

public class with_verify_options : Specification
{
    [Theory]
    [InlineData(true, false, null, null, null, null, null, true)]
    [InlineData(true, false, null, "Register", "{\"code\":\"a\"}", "Lookup", "{\"code\":\"a\"}", true)]
    [InlineData(true, true, null, null, null, null, null, false)]
    [InlineData(true, false, "eventmodel", null, null, null, null, false)]
    [InlineData(false, false, null, "Register", null, null, null, false)]
    [InlineData(true, false, null, null, "{}", null, null, false)]
    [InlineData(true, false, null, null, null, null, "{}", false)]
    [InlineData(true, false, null, "Register", "[1]", null, null, false)]
    [InlineData(true, false, null, null, null, "Lookup", "{\"nested\":{}}", false)]
    public void should_only_accept_consistent_verify_options(bool verify, bool detach, string? engine, string? command, string? arguments, string? query, string? parameters, bool valid)
    {
        var settings = new RunSettings { Verify = verify, Detach = detach, Engine = engine, VerifyCommand = command, VerifyArguments = arguments, VerifyQuery = query, VerifyParameters = parameters };
        (settings.SettingsError() is null).ShouldEqual(valid);
    }

    [Fact] void should_default_the_readiness_timeout_to_300_seconds() => new RunSettings { Verify = true }.ReadinessTimeout.ShouldEqual(TimeSpan.FromSeconds(300));
}
