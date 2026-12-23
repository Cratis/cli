// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Affected.for_XunitV3Execution;

public class when_a_test_fails : given.a_script_runner
{
    int _exitCode;

#pragma warning disable MA0136 // The repository checks out LF line endings, and these specs require a Unix shell.
    async Task Because() => _exitCode = await RunAsync("""
        printf '\033[0m\033[37m%s\033[0m\n' '{"$type":"test-starting","TestUniqueID":"test","TestDisplayName":"Example.FailedTest"}'
        printf '\033[0m\033[37m%s\033[0m\n' '{"$type":"test-failed","TestUniqueID":"test","Messages":["failure detail","inner detail"],"StackTraces":["First.Frame","Second.Frame"]}'
        exit 1
        """);
#pragma warning restore MA0136

    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_keep_the_failure_exit_code() => _exitCode.ShouldEqual(1);
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_show_the_test_that_failed() => Error.ShouldContain("Example.FailedTest");
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_show_the_full_failure() =>
        new[] { "failure detail", "inner detail", "First.Frame", "Second.Frame" }.All(detail => Error.Contains(detail, StringComparison.Ordinal)).ShouldBeTrue();
}
