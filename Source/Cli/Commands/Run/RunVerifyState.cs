// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Cli.Commands.Screenplay;
using Cratis.Scene.Engine.Packages;

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// What one verification has learned and started so far, and the steps it has recorded.
/// </summary>
/// <param name="Settings">The run settings.</param>
/// <param name="Format">The output format.</param>
internal sealed class VerifyState(RunSettings Settings, string Format)
{
    static readonly string[] _order = ["settings", "compile", "admission", "ready", "specs", "smoke", "stop"];

    static readonly TimeSpan _attempt = TimeSpan.FromSeconds(20);
    static readonly TimeSpan _confirm = TimeSpan.FromSeconds(10);
    static readonly TimeSpan _settle = TimeSpan.FromSeconds(2);

    readonly List<VerifyStep> _steps = [];
    readonly List<Task> _offloaded = [];

    /// <summary>Gets the run settings.</summary>
    internal RunSettings Settings { get; } = Settings;

    /// <summary>Gets the output format.</summary>
    internal string Format { get; } = Format;

    /// <summary>Gets or sets the model that is verified.</summary>
    internal FileSystemInfo? Target { get; set; }

    /// <summary>Gets or sets the approved package set.</summary>
    internal ApprovedPackageSet Approved { get; set; } = ApprovedPackageSet.Empty;

    /// <summary>Gets or sets the package mounts.</summary>
    internal StagePackageMounts? Packages { get; set; }

    /// <summary>Gets or sets the sample data seeds.</summary>
    internal string? SeedPlay { get; set; }

    /// <summary>Gets or sets the folder holding the seed file, which is deleted when verification ends.</summary>
    internal DirectoryInfo? SeedDirectory { get; set; }

    /// <summary>Gets or sets the validated model.</summary>
    internal ValidatedScreenplay? Validated { get; set; }

    /// <summary>Gets or sets what the sandbox is launched with.</summary>
    internal RunCommand.RunLaunch? Launch { get; set; }

    /// <summary>Gets or sets the sandbox, once it was started.</summary>
    internal StageSession? Session { get; set; }

    /// <summary>Gets or sets the engine the Stage reported.</summary>
    internal string? Engine { get; set; }

    /// <summary>Gets a value indicating whether the Stage became ready with nothing refused.</summary>
    internal bool Ready => _steps.Exists(step => step.Name == "ready" && step.Status == VerifyStep.Passed);

    bool Cancelled => _steps.Exists(step => string.Equals(step.Error?.Code, "timeout", StringComparison.Ordinal) || string.Equals(step.Error?.Code, "interrupted", StringComparison.Ordinal));

    /// <summary>
    /// Runs a step and records it.
    /// </summary>
    /// <param name="name">The step name.</param>
    /// <param name="body">The step.</param>
    /// <param name="interrupt">Cancelled when the user interrupts.</param>
    /// <param name="budget">Cancelled when the budget runs out or the user interrupts.</param>
    /// <returns>True when the step did not fail.</returns>
    internal async Task<bool> Run(string name, Func<Task<VerifyStep>> body, CancellationToken interrupt, CancellationToken budget)
    {
        if (Cancelled)
        {
            _steps.Add(VerifyStep.Skip(name));
            return false;
        }

        var started = Stopwatch.GetTimestamp();
        VerifyStep step;
        try
        {
            budget.ThrowIfCancellationRequested();
            step = await body();

            // A step that failed because it was cancelled is reported as the timeout or interrupt, never as its own defect.
            interrupt.ThrowIfCancellationRequested();
            budget.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException)
        {
            step = interrupt.IsCancellationRequested
                ? VerifyStep.Failure(name, ExitCodes.Inconclusive, new("interrupted", $"The verification was interrupted during {name}"))
                : VerifyStep.Failure(name, ExitCodes.ServerError, new("timeout", $"The verification ran out of time during {name}"));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            step = VerifyStep.Failure(name, ExitCodes.UnexpectedError, new("unexpected", exception.Message));
        }

        step = step with { Name = name, DurationMs = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds };
        _steps.Add(step);
        return step.Status != VerifyStep.Failed;
    }

    /// <summary>
    /// Runs work the compiler or evaluator cannot cancel, so that the deadline and interrupts are honored while it finishes on its own.
    /// </summary>
    /// <typeparam name="T">The result.</typeparam>
    /// <param name="work">The work.</param>
    /// <param name="cancellationToken">The deadline and interrupt.</param>
    /// <returns>The result, or a cancellation.</returns>
    internal async Task<T> Offload<T>(Func<T> work, CancellationToken cancellationToken)
    {
        var task = Task.Run(work, CancellationToken.None);
        _offloaded.Add(task);
        return await task.WaitAsync(cancellationToken);
    }

    /// <summary>
    /// Gives work that was abandoned on a deadline a moment to finish, and observes its outcome so nothing is left unobserved.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    internal async Task Settle()
    {
        try
        {
            await Task.WhenAll(_offloaded).WaitAsync(_settle);
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
        {
            // Abandoned work is left to finish on its own.
        }

        foreach (var task in _offloaded.Where(task => !task.IsCompleted)) _ = task.ContinueWith(static finished => finished.Exception, TaskScheduler.Default);
    }

    /// <summary>
    /// Stops the sandbox and confirms it is gone. This is outside the budget and never skipped when a sandbox was started.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    internal async Task Stop()
    {
        if (Session is not { } session)
        {
            _steps.Add(VerifyStep.Skip("stop", "no sandbox was started"));
            return;
        }

        var started = Stopwatch.GetTimestamp();
        var stopped = false;
        try
        {
            // Stopping a container that is already gone is not an error. Each attempt is bounded, and removal is the last resort.
            stopped = await Remove(session.Name, ["stop", session.Name]) || await Remove(session.Name, ["rm", "--force", session.Name]);
        }
        finally
        {
            await Reap(session);
        }

        var step = new VerifyStep { Name = "stop", Container = session.Name, Stopped = stopped, DurationMs = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds };
        _steps.Add(stopped ? step : step with { Status = VerifyStep.Failed, ExitCode = ExitCodes.ServerError, Error = new("stop-unconfirmed", $"The container {session.Name} could not be confirmed gone; check 'docker ps -a'") });
    }

    /// <summary>
    /// Builds the report from the steps recorded so far.
    /// </summary>
    /// <param name="elapsed">How long the verification took.</param>
    /// <param name="timeoutSeconds">The budget.</param>
    /// <returns>The report.</returns>
    internal RunVerificationReport Report(TimeSpan elapsed, int timeoutSeconds)
    {
        var steps = _order.Select(name => _steps.FirstOrDefault(step => step.Name == name) ?? VerifyStep.Skip(name)).ToArray();
        var failed = steps.FirstOrDefault(step => step.Status == VerifyStep.Failed);
        var stage = Session is { } session && Launch is { } launch
            ? new VerifyStage($"{StageContainer.Image}:{Settings.Tag}", Engine ?? launch.Engine, session.Name, launch.Endpoints.Api)
            : null;
        return new(
            RunVerificationReport.SchemaName,
            Target?.FullName ?? Settings.Path ?? Directory.GetCurrentDirectory(),
            failed is null,
            failed?.Name,
            failed?.ExitCode ?? ExitCodes.Success,
            (long)elapsed.TotalMilliseconds,
            timeoutSeconds,
            stage,
            steps);
    }

    static async Task<bool> Remove(string name, IReadOnlyList<string> arguments)
    {
        await DockerCli.Query(arguments, _attempt);
        var started = Stopwatch.GetTimestamp();
        do
        {
            // The exact name, in all states: a stopped container that was not removed is not gone.
            var listed = await DockerCli.Query(["ps", "--all", "--quiet", "--filter", $"name=^{name}$"], _confirm - Stopwatch.GetElapsedTime(started));
            if (listed.Succeeded && listed.Output.Trim().Length == 0) return true;
            await Task.Delay(StageReadiness.PollInterval);
        }
        while (Stopwatch.GetElapsedTime(started) < _confirm);
        return false;
    }

    static async Task Reap(StageSession session)
    {
        try
        {
            session.Detach();
            using var limit = new CancellationTokenSource(_settle);
            await session.WaitForExit(limit.Token);
        }
        catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
        {
            // The follower already exited, or did not exit in time and is left to the operating system.
        }
        finally
        {
            session.Dispose();
        }
    }
}
