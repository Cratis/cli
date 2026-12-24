// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Cli.Commands.Affected.for_XunitV3Execution;

public class when_the_caller_cancels : given.a_script_runner
{
    Exception? _exception;
    bool _childGone;

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
#pragma warning disable MA0136 // The repository checks out LF line endings, and these specs require a Unix shell.
        const string script = """
            sleep 30 &
            echo "$!" > child.pid.tmp
            mv child.pid.tmp child.pid
            wait
            """;
#pragma warning restore MA0136
        var running = RunAsync(script, cancellationToken: cancellation.Token);
        var pidFile = Path.Combine(DirectoryPath, "child.pid");

        // The script is a separate process, so its file is the only signal that the child has started.
        while (!File.Exists(pidFile) && !running.IsCompleted)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), cancellation.Token);
        }

        var pid = int.Parse(await File.ReadAllTextAsync(pidFile, cancellation.Token), CultureInfo.InvariantCulture);
        await cancellation.CancelAsync();
        _exception = await Catch.Exception(() => running);
        _childGone = await ChildWentAway(pid);
    }

    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_cancel_the_run() => (_exception is OperationCanceledException).ShouldBeTrue();
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_stop_the_child_process() => _childGone.ShouldBeTrue();
}
