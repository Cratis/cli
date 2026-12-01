// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Cli.Commands.Build;

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// Runs the <c language="csharp">docker</c> executable and reads back what it wrote, for callers that only
/// want an answer rather than a running process.
/// </summary>
public static class DockerCli
{
    /// <summary>
    /// Runs Docker with the given arguments and returns its standard output.
    /// </summary>
    /// <param name="arguments">The arguments to invoke <c language="csharp">docker</c> with.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Standard output, or an empty string when Docker could not be run at all - not installed, not
    /// on the PATH, or the call was cancelled. Every caller here treats that the same as "nothing to report"
    /// rather than an error, because a machine with no Docker on it is not a broken one.</returns>
    public static async Task<string> Run(IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
    {
        try
        {
            using var process = Start(arguments);
            if (process is null)
            {
                return string.Empty;
            }

            var output = process.StandardOutput.ReadToEndAsync(cancellationToken);

            // Standard error is drained rather than shown - by the time a caller here asks, a complaint from
            // Docker is not worth putting in front of anyone; "nothing to report" is the answer either way.
            await process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            return await output;
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <summary>
    /// Runs Docker with the given arguments and reports whether it succeeded, along with what it wrote.
    /// </summary>
    /// <param name="arguments">The arguments to invoke <c language="csharp">docker</c> with.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The exit code and what Docker wrote to standard error. The exit code is -1 when Docker could not be run at all.</returns>
    public static async Task<(int ExitCode, string Error)> Execute(IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
    {
        try
        {
            using var process = Start(arguments);
            if (process is null)
            {
                return (-1, "docker could not be started");
            }

            var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var error = await process.StandardError.ReadToEndAsync(cancellationToken);
            await output;
            await process.WaitForExitAsync(cancellationToken);
            return (process.ExitCode, error.Trim());
        }
        catch (Win32Exception)
        {
            return (-1, "docker could not be started");
        }
    }

    /// <summary>
    /// Runs Docker with the given arguments for at most <paramref name="within"/>, keeping the exit status apart from the output.
    /// </summary>
    /// <param name="arguments">The arguments to invoke <c language="csharp">docker</c> with.</param>
    /// <param name="within">The longest the call may take; Docker is killed when it is exceeded.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The outcome: the output when Docker succeeded, a failed status (including a call that ran out of time), or unavailable when Docker could not be started.</returns>
    public static async Task<DockerResult> Query(IReadOnlyList<string> arguments, TimeSpan within, CancellationToken cancellationToken = default)
    {
        if (within <= TimeSpan.Zero) return new(DockerOutcome.Failed, string.Empty, "no time left");

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(within);
        Process? process = null;
        try
        {
            process = Start(arguments);
            if (process is null) return new(DockerOutcome.Unavailable, string.Empty, "docker could not be started");

            var output = process.StandardOutput.ReadToEndAsync(limit.Token);
            var error = process.StandardError.ReadToEndAsync(limit.Token);
            await process.WaitForExitAsync(limit.Token);
            var text = await output;
            var errorText = (await error).Trim();
            return process.ExitCode == 0
                ? new(DockerOutcome.Succeeded, text, errorText)
                : new(DockerOutcome.Failed, text, errorText);
        }
        catch (Win32Exception)
        {
            return new(DockerOutcome.Unavailable, string.Empty, "docker could not be started");
        }
        catch (OperationCanceledException)
        {
            return new(DockerOutcome.Failed, string.Empty, "docker did not answer in time");
        }
        finally
        {
            if (process is not null)
            {
                try
                {
                    if (!process.HasExited) process.Kill(true);
                }
                catch (InvalidOperationException)
                {
                    // Already gone.
                }

                process.Dispose();
            }
        }
    }

    static Process? Start(IReadOnlyList<string> arguments)
    {
        var start = BuildChildEnvironment.Start("docker", arguments, Environment.CurrentDirectory, null);
        var process = Process.Start(start);
        process?.StandardInput.Close();
        return process;
    }
}
