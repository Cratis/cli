// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// Finds and stops the Stage sandboxes <c language="csharp">cratis run</c> started, by the name each was given.
/// </summary>
public static class StageSandboxes
{
    /// <summary>
    /// Lists the names of the running sandboxes.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The names, in the order Docker reports them; empty when none run or Docker is not available.</returns>
    public static async Task<IReadOnlyList<string>> Running(CancellationToken cancellationToken = default)
    {
        var output = await DockerCli.Run(StageContainer.BuildListArguments(), cancellationToken);
        return [.. output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(name => name.StartsWith(StageContainer.NamePrefix, StringComparison.Ordinal))];
    }

    /// <summary>
    /// Asks Docker to stop a sandbox and waits until Docker confirms it is gone.
    /// </summary>
    /// <param name="name">The name of the sandbox.</param>
    /// <param name="within">The total time for the stop and the confirmation; every Docker call is limited to what remains of it.</param>
    /// <returns>True only when a query that succeeded showed the sandbox absent in time.</returns>
    public static async Task<bool> Stop(string name, TimeSpan within)
    {
        var started = Stopwatch.GetTimestamp();
        var stopAccepted = false;

        while (Remaining(started, within) > TimeSpan.Zero)
        {
            if (!stopAccepted)
            {
                stopAccepted = (await DockerCli.Query(StageContainer.BuildStopArguments(name), Remaining(started, within))).Succeeded;
            }

            if (await Absent(name, Remaining(started, within)))
            {
                return true;
            }

            var pause = Remaining(started, within);
            if (pause > TimeSpan.Zero) await Task.Delay(pause < StageReadiness.PollInterval ? pause : StageReadiness.PollInterval, CancellationToken.None);
        }

        return false;
    }

    /// <summary>
    /// Waits until Docker says the sandbox is gone.
    /// </summary>
    /// <param name="name">The name of the sandbox.</param>
    /// <param name="within">How long to wait.</param>
    /// <returns>True when a successful query showed the sandbox gone in time; a failed or unavailable Docker never counts.</returns>
    public static async Task<bool> StoppedWithin(string name, TimeSpan within)
    {
        var started = Stopwatch.GetTimestamp();

        while (Remaining(started, within) > TimeSpan.Zero)
        {
            if (await Absent(name, Remaining(started, within)))
            {
                return true;
            }

            var pause = Remaining(started, within);
            if (pause > TimeSpan.Zero) await Task.Delay(pause < StageReadiness.PollInterval ? pause : StageReadiness.PollInterval, CancellationToken.None);
        }

        return false;
    }

    static TimeSpan Remaining(long started, TimeSpan within) => within - Stopwatch.GetElapsedTime(started);

    static async Task<bool> Absent(string name, TimeSpan within)
    {
        var result = await DockerCli.Query(StageContainer.BuildIsRunningArguments(name), within);
        return result.Succeeded && !StageContainer.IsRunningFrom(result.Output);
    }
}
