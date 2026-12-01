// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Templating.PostActions;

namespace Cratis.Cli.for_CliUpdate;

public class when_a_child_process_is_cancelled : Specification
{
    public static bool NonWindows => !OperatingSystem.IsWindows();

    Exception? _exception;
    TimeSpan _elapsed;

    async Task Because()
    {
        var startInfo = new ProcessStartInfo("/bin/sh")
        {
            ArgumentList = { "-c", "sleep 60 & wait" },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        // The grandchild holds the pipes open, so returning early proves the whole tree was killed.
        var stopwatch = Stopwatch.StartNew();
        try
        {
            await ChildProcess.Run(startInfo, cancellation.Token).WaitAsync(TimeSpan.FromSeconds(10));
        }
        catch (Exception exception)
        {
            _exception = exception;
        }

        _elapsed = stopwatch.Elapsed;
    }

    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_surface_the_cancellation() => (_exception is OperationCanceledException).ShouldBeTrue();

    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_return_once_the_process_tree_is_gone() => (_elapsed < TimeSpan.FromSeconds(30)).ShouldBeTrue();
}
