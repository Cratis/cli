// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// Finds and stops the Stage sandboxes <c language="csharp">cratis run</c> started, by the name each was given.
/// </summary>
public static class StageSandboxes
{
    internal static readonly TimeSpan DefaultStopTimeout = TimeSpan.FromSeconds(30);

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
    /// Asks Docker to stop a sandbox, forcibly removes it if needed, and waits until Docker confirms it is gone.
    /// </summary>
    /// <param name="name">The name of the sandbox.</param>
    /// <param name="within">The total time for the stop and the confirmation; every Docker call is limited to what remains of it.</param>
    /// <returns>True only when a query that succeeded showed the sandbox absent in time.</returns>
    public static Task<bool> Stop(string name, TimeSpan within) => Stop(name, within, StageContainer.BuildExistsByNameArguments(name));

    /// <summary>
    /// Waits until Docker says the sandbox is gone.
    /// </summary>
    /// <param name="name">The name of the sandbox.</param>
    /// <param name="within">How long to wait.</param>
    /// <returns>True when a successful query showed the sandbox gone in time; a failed or unavailable Docker never counts.</returns>
    public static Task<bool> StoppedWithin(string name, TimeSpan within) => StoppedWithin(StageContainer.BuildExistsByNameArguments(name), within);

    internal static Task<bool> StopById(string id, TimeSpan within) => Stop(id, within, StageContainer.BuildExistsArguments(id));

    internal static async Task<string> ModelSource(string name, CancellationToken cancellationToken)
    {
        var result = await DockerCli.Query(StageContainer.BuildModelSourceArguments(name), TimeSpan.FromSeconds(2), cancellationToken);
        return result.Succeeded ? StageDisplay.Text(result.Output) : string.Empty;
    }

    internal static Task<bool> WithStopProgress(string format, Func<Task<bool>> stop) =>
        format == OutputFormats.Table && GlobalSettings.IsInteractiveEnvironment()
            ? AnsiConsole.Status()
                .Spinner(Spinner.Known.Dots)
                .SpinnerStyle(new Style(OutputFormatter.Accent))
                .StartAsync("Waiting for the container to be removed...", _ => stop())
            : stop();

    static async Task<bool> Stop(string target, TimeSpan within, IReadOnlyList<string> exists)
    {
        var started = Stopwatch.GetTimestamp();

        // Keep time for both force-removal and confirmation even when the graceful Docker call hangs.
        var gracefulBudget = within * (2d / 3d);
        await DockerCli.Query(StageContainer.BuildStopArguments(target), Remaining(started, gracefulBudget));
        var absent = await Absent(exists, Remaining(started, gracefulBudget))
            ?? await StoppedWithin(exists, Remaining(started, gracefulBudget));
        if (absent)
        {
            return true;
        }

        await DockerCli.Query(StageContainer.BuildRemoveArguments(target), Remaining(started, within) / 2);
        return await StoppedWithin(exists, Remaining(started, within));
    }

    static async Task<bool> StoppedWithin(IReadOnlyList<string> exists, TimeSpan within)
    {
        var started = Stopwatch.GetTimestamp();

        while (Remaining(started, within) > TimeSpan.Zero)
        {
            if (await Absent(exists, Remaining(started, within)) is true)
            {
                return true;
            }

            var pause = Remaining(started, within);
            if (pause > TimeSpan.Zero) await Task.Delay(pause < StageReadiness.PollInterval ? pause : StageReadiness.PollInterval, CancellationToken.None);
        }

        return false;
    }

    static TimeSpan Remaining(long started, TimeSpan within) => within - Stopwatch.GetElapsedTime(started);

    static async Task<bool?> Absent(IReadOnlyList<string> exists, TimeSpan within)
    {
        var result = await DockerCli.Query(exists, within);
        return result.Succeeded ? string.IsNullOrWhiteSpace(result.Output) : null;
    }
}
