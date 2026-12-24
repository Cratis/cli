// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using Cratis.Affected;

namespace Cratis.Cli.Commands.Affected.for_XunitV3Execution;

public class when_waiting_for_pipes_after_the_runner_exits : given.a_script_runner
{
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))]
    async Task should_keep_the_runners_exit_code_when_the_wait_is_cancelled()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var interrupt = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token);
        var pids = new TaskCompletionSource<int[]>(TaskCreationOptions.RunContinuationsAsynchronously);
#pragma warning disable MA0136 // The repository checks out LF line endings, and these specs require a Unix shell.
        const string script = """
            sleep 30 &
            printf '%s %s\n' "$$" "$!"
            while [ ! -f release ]; do sleep 0.1; done
            exit 17
            """;
#pragma warning restore MA0136
        var run = ProcessRunner.RunRedirectedAsync(
            ["/bin/sh", "-c", script], DirectoryPath, (line => pids.TrySetResult(ParsePids(line)), _ => { }), interrupt.Token);
        var ids = await pids.Task.WaitAsync(deadline.Token);
        using var parent = Process.GetProcessById(ids[0]);
        using var child = Process.GetProcessById(ids[1]);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(DirectoryPath, "release"), string.Empty, deadline.Token);
            await parent.WaitForExitAsync(deadline.Token);
            run.IsCompleted.ShouldBeFalse();
            await interrupt.CancelAsync();
            (await run).ShouldEqual(17);
        }
        finally
        {
            if (!child.HasExited)
            {
                child.Kill();
            }
        }
    }

    static int[] ParsePids(string line) => [.. line.Split(' ').Select(pid => int.Parse(pid, CultureInfo.InvariantCulture))];
}
