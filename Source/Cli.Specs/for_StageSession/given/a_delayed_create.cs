// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Cli.for_RunCommand.given;

namespace Cratis.Cli.for_StageSession.given;

/// <summary>
/// Puts a <c language="csharp">docker</c> on the path whose <c language="csharp">run</c> reports the container it created
/// through <c language="csharp">--cidfile</c> and then takes its time, abandons the start while it does, and keeps the
/// clean-up budgets short.
/// </summary>
public class a_delayed_create : a_run_command
{
    protected const string OwnedId = "owned0123";

    protected Exception? _error_from_start;

    TimeSpan _previousCleanup;
    TimeSpan _previousSettle;

    /// <summary>
    /// Replaces Docker with the delayed create.
    /// </summary>
    /// <param name="removeWorks">Whether removing the container takes effect.</param>
    protected void InstallDelayedCreate(bool removeWorks)
    {
        if (OperatingSystem.IsWindows()) return;
        var removed = Path.Combine(_tools, "removed");
        File.WriteAllText(
            Path.Combine(_tools, "docker"),
            $"#!/bin/sh\nprintf '%s\\n' \"$@\" >> '{_dockerArguments}'\n" +
            "case \"$1\" in\n" +
            $"run) prev=; for a; do if [ \"$prev\" = --cidfile ]; then printf '{OwnedId}' > \"$a\"; fi; prev=$a; done; /bin/sleep 60 ;;\n" +
            $"rm) {(removeWorks ? $": > '{removed}'" : "exit 1")} ;;\n" +
            $"ps) if [ -e '{removed}' ]; then exit 0; fi; printf '%s\\n' '{OwnedId}' ;;\n" +
            "esac\n");
    }

    /// <summary>
    /// Starts a detached container under the name of another one and cancels once Docker has been asked to create it.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected async Task AbandonStart()
    {
        if (OperatingSystem.IsWindows()) return;
        using var cancel = new CancellationTokenSource();
        var start = StageSession.StartDetached("cratis-stage-same", "image", ["run", "-d", "--name", "cratis-stage-same"], true, cancel.Token);
        var waited = Stopwatch.StartNew();
        while (!DockerArguments.Contains("--cidfile") && waited.Elapsed < TimeSpan.FromSeconds(10)) await Task.Delay(20, TestContext.Current.CancellationToken);
        await cancel.CancelAsync();
        _error_from_start = await Catch.Exception(() => start).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
    }

    void Establish()
    {
        _previousCleanup = StageOwnership.CleanupTimeout;
        _previousSettle = StageOwnership.SettleTimeout;
        StageOwnership.CleanupTimeout = TimeSpan.FromSeconds(2);
        StageOwnership.SettleTimeout = TimeSpan.FromSeconds(1);
    }

    void Destroy()
    {
        StageOwnership.CleanupTimeout = _previousCleanup;
        StageOwnership.SettleTimeout = _previousSettle;
    }
}
