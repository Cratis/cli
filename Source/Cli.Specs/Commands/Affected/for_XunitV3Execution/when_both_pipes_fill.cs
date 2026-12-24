// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Affected.for_XunitV3Execution;

public class when_both_pipes_fill : given.a_script_runner
{
    int _exitCode;

#pragma warning disable MA0136 // The repository checks out LF line endings, and these specs require a Unix shell.
    async Task Because() => _exitCode = await RunAsync("""
        (head -c 262144 /dev/zero | tr '\000' o) &
        head -c 262144 /dev/zero | tr '\000' e >&2
        wait
        """);
#pragma warning restore MA0136

    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_pass() => _exitCode.ShouldEqual(0);
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_forward_stdout() => Output.Count(character => character == 'o').ShouldEqual(262144);
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_forward_stderr() => Error.Count(character => character == 'e').ShouldEqual(262144);
}
