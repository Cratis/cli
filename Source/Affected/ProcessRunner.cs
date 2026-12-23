// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Diagnostics;

namespace Cratis.Affected;

/// <summary>
/// Runs child processes with an argument list, never through a shell.
/// </summary>
public static class ProcessRunner
{
    /// <summary>
    /// Runs a process and captures its output.
    /// </summary>
    /// <param name="fileName">The executable.</param>
    /// <param name="arguments">The arguments, passed as separate values.</param>
    /// <param name="workingDirectory">The working directory.</param>
    /// <returns>The exit code and captured output.</returns>
    public static ProcessResult Run(string fileName, IEnumerable<string> arguments, string workingDirectory)
    {
        using var process = Start(fileName, arguments, workingDirectory, redirect: true);
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return new ProcessResult(process.ExitCode, output, error.GetAwaiter().GetResult());
    }

    /// <summary>
    /// Runs a process with its output passed straight through to this process.
    /// </summary>
    /// <param name="fileName">The executable.</param>
    /// <param name="arguments">The arguments, passed as separate values.</param>
    /// <param name="workingDirectory">The working directory.</param>
    /// <param name="cancellationToken">Cancels the wait and kills the process.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunInheritedAsync(string fileName, IEnumerable<string> arguments, string workingDirectory, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var process = Start(fileName, arguments, workingDirectory, redirect: false);
        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            await StopProcessAsync(process);
            throw;
        }

        return process.ExitCode;
    }

    internal static async Task<int> RunRedirectedAsync(
        IReadOnlyList<string> command,
        string workingDirectory,
        (Action<string> Output, Action<string> Error) streams,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var process = Start(command[0], command.Skip(1), workingDirectory, redirect: true);
        using var reading = new CancellationTokenSource();
        var stdout = DrainInBackground(process.StandardOutput, streams.Output, reading.Token);
        var stderr = DrainInBackground(process.StandardError, streams.Error, reading.Token);
        try
        {
            await WaitForProcessAsync(process, cancellationToken);
            await DrainAfterExitAsync(Task.WhenAll(stdout, stderr), cancellationToken);
        }
        finally
        {
            await reading.CancelAsync();
        }

        return process.ExitCode;
    }

    static async Task WaitForProcessAsync(Process process, CancellationToken cancellationToken)
    {
        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            if (process.HasExited)
            {
                return;
            }

            await StopProcessAsync(process);
            throw;
        }
    }

    static async Task DrainAfterExitAsync(Task drains, CancellationToken cancellationToken)
    {
        try
        {
            // A test can leave a descendant holding the pipe after the test process has exited.
            await drains.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
        {
            // Cancellation or a timeout during the pipe drain does not change the process's exit code.
        }
    }

    static Task DrainInBackground(StreamReader reader, Action<string> forward, CancellationToken cancellationToken) =>
        Task.Run(() => DrainAsync(reader, forward, cancellationToken));

    static async Task DrainAsync(StreamReader reader, Action<string> forward, CancellationToken cancellationToken)
    {
        try
        {
            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                forward(line);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (IOException)
        {
            // A closed input pipe has no more output to drain.
        }
        catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    static async Task StopProcessAsync(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await process.WaitForExitAsync(deadline.Token);
        }
        catch (Exception exception) when (exception is AggregateException or Win32Exception or OperationCanceledException ||
                                          (exception is InvalidOperationException && process.HasExited))
        {
            // Killing is best effort; do not hide the original cancellation or block later runs.
        }
    }

    static Process Start(string fileName, IEnumerable<string> arguments, string workingDirectory, bool redirect)
    {
        var info = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = redirect,
            RedirectStandardError = redirect,
            UseShellExecute = false
        };

        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        return Process.Start(info) ?? throw new AffectedException($"Could not start '{fileName}'.");
    }
}
