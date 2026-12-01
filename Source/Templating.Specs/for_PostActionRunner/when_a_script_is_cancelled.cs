// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Templating.PostActions;
using Cratis.Templating.Specs.for_PostActionRunner.given;

namespace Cratis.Templating.Specs.for_PostActionRunner;

public class when_a_script_is_cancelled : a_runner
{
    public static bool NonWindows => !OperatingSystem.IsWindows();

    Exception? _exception;
    TimeSpan _elapsed;

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        // The grandchild holds the pipes open, so returning early proves the whole tree was killed.
        var stopwatch = Stopwatch.StartNew();
        try
        {
            await RunScript.Run(
                Action("3A7C4B45-1F5D-4A30-959A-51B88E82B5D2", args: new Dictionary<string, string>
                {
                    ["executable"] = "/bin/sh",
                    ["args"] = "-c \"sleep 60 & wait\""
                }),
                ResultFor(Path.GetTempPath()),
                ScriptPolicy.Allow,
                cancellation.Token).WaitAsync(TimeSpan.FromSeconds(10));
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
