// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using Cratis.Templating.PostActions;

namespace Cratis.Cli.for_CliUpdate;

public class when_a_detached_child_holds_the_pipes : Specification
{
    readonly List<int> _detached = [];
    string _directory = null!;
    ChildProcessResult _finished = null!;
    Exception? _cancelled;

    public static bool NonWindows => !OperatingSystem.IsWindows();

    ProcessStartInfo Shell(string name, string tail) => new("/bin/sh")
    {
        // The subshell exits at once, leaving the sleeper outside the shell's process tree with the pipes inherited.
        ArgumentList = { "-c", $"(sleep 30 & echo $! > '{Path.Combine(_directory, name)}'); {tail}" },
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false
    };

    void Establish() => _directory = Directory.CreateTempSubdirectory("cratis-detached-").FullName;

    async Task Because()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        _finished = (await ChildProcess.Run(Shell("finished", "exit 0"), CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10)))!;
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        try
        {
            await ChildProcess.Run(Shell("cancelled", "exec sleep 30"), cancellation.Token).WaitAsync(TimeSpan.FromSeconds(10));
        }
        catch (Exception exception)
        {
            _cancelled = exception;
        }

        foreach (var name in new[] { "finished", "cancelled" })
        {
            var file = Path.Combine(_directory, name);
            if (File.Exists(file) && int.TryParse((await File.ReadAllTextAsync(file)).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var pid))
            {
                _detached.Add(pid);
            }
        }
    }

    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_return_after_exit_without_waiting_for_the_pipes() => _finished.ExitCode.ShouldEqual(0);
    [Fact(Skip = "Requires a Unix shell.", SkipUnless = nameof(NonWindows))] void should_surface_cancellation_without_waiting_for_the_pipes() => (_cancelled is OperationCanceledException).ShouldBeTrue();

    void Destroy()
    {
        foreach (var pid in _detached)
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                process.Kill(entireProcessTree: true);
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
            {
                // The sleeper may already have exited.
            }
        }

        Directory.Delete(_directory, recursive: true);
    }
}
