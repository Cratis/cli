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
    /// Starts the process, drains its redirected streams concurrently with the wait and returns the result.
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

        var output = startInfo.RedirectStandardOutput ? Drain(process.StandardOutput) : Task.FromResult(string.Empty);
        var error = startInfo.RedirectStandardError ? Drain(process.StandardError) : Task.FromResult(string.Empty);
        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            await Terminate(process, output, error);
            throw;
        }

        await Task.WhenAll(output, error);
        return new ChildProcessResult(process.ExitCode, await output, await error);
    }

    static async Task Terminate(Process process, Task output, Task error)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // The process already exited.
        }

        await process.WaitForExitAsync(CancellationToken.None);
        await Task.WhenAll(output, error);
    }

    static async Task<string> Drain(StreamReader reader)
    {
        var tail = new StringBuilder();
        var buffer = new char[4096];
        int read;
        while ((read = await reader.ReadAsync(buffer)) > 0)
        {
            tail.Append(buffer, 0, read);
            if (tail.Length > TailLimit * 2)
            {
                tail.Remove(0, tail.Length - TailLimit);
            }
        }

        return tail.Length > TailLimit ? tail.ToString(tail.Length - TailLimit, TailLimit) : tail.ToString();
    }
}
