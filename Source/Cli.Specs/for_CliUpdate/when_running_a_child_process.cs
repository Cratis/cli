// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.for_CliUpdate;

public class when_running_a_child_process : Specification
{
    ChildProcessResult _chatty = null!;
    ChildProcessResult _failing = null!;
    ChildProcessResult _succeeding = null!;

    static ProcessStartInfo Shell(string script) => new("/bin/sh")
    {
        ArgumentList = { "-c", script },
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false
    };

    async Task Because()
    {
        // Both streams exceed the pipe buffer, and only the tail is kept.
        _chatty = (await ChildProcess.Run(Shell("head -c 3000000 /dev/zero | tr '\\0' e >&2; head -c 3000000 /dev/zero | tr '\\0' o"), CancellationToken.None))!;
        _failing = (await ChildProcess.Run(Shell("echo out; echo broken >&2; exit 3"), CancellationToken.None))!;
        _succeeding = (await ChildProcess.Run(Shell("echo fine"), CancellationToken.None))!;
    }

    [Fact] void should_complete_with_the_exit_code_when_both_streams_are_chatty() => _chatty.ExitCode.ShouldEqual(0);
    [Fact] void should_bound_the_kept_output() => _chatty.Output.Length.ShouldEqual(ChildProcess.TailLimit);
    [Fact] void should_bound_the_kept_error() => _chatty.Error.Length.ShouldEqual(ChildProcess.TailLimit);
    [Fact] void should_report_the_failing_exit_code() => _failing.ExitCode.ShouldEqual(3);
    [Fact] void should_keep_the_error_of_a_failure() => _failing.Error.Trim().ShouldEqual("broken");
    [Fact] void should_keep_the_output_of_a_failure() => _failing.Output.Trim().ShouldEqual("out");
    [Fact] void should_keep_the_output_of_a_success() => _succeeding.Output.Trim().ShouldEqual("fine");
}
