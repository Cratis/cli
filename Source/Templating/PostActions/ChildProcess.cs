// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text;

namespace Cratis.Templating.PostActions;

/// <summary>
/// The captured result of a finished child process: the exit code and the tail of each output stream.
/// </summary>
/// <param name="ExitCode">The process exit code.</param>
/// <param name="Output">The tail of standard output; empty when it was not redirected.</param>
/// <param name="Error">The tail of standard error; empty when it was not redirected.</param>
internal sealed record ChildProcessResult(int ExitCode, string Output, string Error);

/// <summary>
/// Runs a child process while draining every redirected stream, keeping only a bounded tail of each,
/// and killing the whole process tree when the run is cancelled.
/// </summary>
internal static class ChildProcess
{
    internal const int TailLimit = 1024 * 1024;

    /// <summary>
    /// Generous enough that a loaded machine still delivers the final output; it only elapses when a descendant holds a pipe.
    /// </summary>
    static readonly TimeSpan _drainGrace = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Starts the process, drains its redirected streams concurrently with the wait and returns the result.
    /// A descendant that keeps a pipe open after the process ends cannot hold the caller: after a short
    /// grace the drains are abandoned and what was captured so far is returned.
    /// </summary>
    /// <param name="startInfo">The process to start.</param>
    /// <param name="cancellationToken">Cancels the run; the process tree is killed and awaited first.</param>
    /// <returns>The result, or null when the process could not be started.</returns>
    internal static async Task<ChildProcessResult?> Run(ProcessStartInfo startInfo, CancellationToken cancellationToken)
    {
        using var process = Process.Start(startInfo);
        if (process is null)
        {
            return null;
        }

        var output = new TailBuffer();
        var error = new TailBuffer();
        var drains = Task.WhenAll(
            startInfo.RedirectStandardOutput ? Drain(process.StandardOutput, output) : Task.CompletedTask,
            startInfo.RedirectStandardError ? Drain(process.StandardError, error) : Task.CompletedTask);
        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            Kill(process);
            await process.WaitForExitAsync(CancellationToken.None);
            await Settle(drains);
            throw;
        }

        await Settle(drains);
        return new ChildProcessResult(process.ExitCode, output.ToString(), error.ToString());
    }

    static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException)
        {
            // The process already exited, or part of its tree could not be killed; cancellation still wins.
        }
    }

    static async Task Settle(Task drains)
    {
        try
        {
            await drains.WaitAsync(_drainGrace);
        }
        catch (TimeoutException)
        {
            // A descendant outside the process tree still holds the pipe; keep what was captured.
        }
    }

    static async Task Drain(StreamReader reader, TailBuffer tail)
    {
        var buffer = new char[4096];
        try
        {
            int read;
            while ((read = await reader.ReadAsync(buffer)) > 0)
            {
                tail.Append(buffer, read);
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            // The pipe was closed while draining; the tail captured so far stands.
        }
    }

    sealed class TailBuffer
    {
        readonly StringBuilder _text = new();
        readonly object _lock = new();

        public void Append(char[] buffer, int count)
        {
            lock (_lock)
            {
                _text.Append(buffer, 0, count);
                if (_text.Length > TailLimit * 2)
                {
                    _text.Remove(0, _text.Length - TailLimit);
                }
            }
        }

        public override string ToString()
        {
            lock (_lock)
            {
                return _text.Length > TailLimit ? _text.ToString(_text.Length - TailLimit, TailLimit) : _text.ToString();
            }
        }
    }
}
