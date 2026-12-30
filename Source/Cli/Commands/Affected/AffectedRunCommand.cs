// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Affected;

namespace Cratis.Cli.Commands.Affected;

/// <summary>
/// Selects tests for a change and runs them. On the default branch it runs everything with coverage attribution and refreshes the coverage maps.
/// </summary>
[LlmDescription("Selects the tests a change can reach and runs them, writing TRX results. With --mode merge it runs every test unit in isolation under dotnet-coverage, writes one deterministic coverage map per test project to .cratis/affected/maps, and deletes maps of removed test projects; it never commits. Exit code is the test result.")]
[CommandEffect(CommandEffect.Local)]
[CliCommand("run", "Select and run the tests a change can reach", Branch = typeof(AffectedBranch))]
[CliExample("affected", "run", "--from", "origin/main")]
[CliExample("affected", "run", "--mode", "merge")]
[LlmOutputAdvice("plain", "The selection table and readable test progress and failures.")]
[LlmOption("--from", "string", "Ref the change is measured against (default origin/main)")]
[LlmOption("--to", "string", "Ref being tested (default HEAD)")]
[LlmOption("--mode", "string", "pr, merge or nightly (default pr)")]
[LlmOption("--level", "string", "project or test (default test)")]
[LlmOption("--run-all", "bool", "Force a full run")]
[LlmOption("--results-directory", "string", "Where TRX results are written (default affected-results)")]
[LlmOption("--collector", "string", "Coverage collector for merge mode (default dotnet-coverage)")]
[LlmOption("--projects", "string", "Comma separated test projects whose maps a merge run builds (default all)")]
[LlmOption("--parallelism", "int", "How many coverage runs run at once in merge mode (default 1)")]
[LlmOption("--spec-hang-warn-seconds", "int", "Seconds without progress in a spec class before warning (default 120)")]
[LlmOption("--spec-hang-timeout-seconds", "int", "Seconds without progress in a spec class before stopping the process (default 300)")]
[LlmOption("--no-spec-hang-watchdog", "bool", "Run without the spec hang watchdog")]
[LlmOption("--no-build", "bool", "Run the output an earlier step built, compiling nothing")]
[LlmOption("--shard", "string", "Run one part of the selection, as index/count (for example 2/4)")]
public sealed class AffectedRunCommand : AsyncCommand<AffectedRunSettings>
{
    /// <inheritdoc/>
    public override async Task<int> ExecuteAsync(CommandContext context, AffectedRunSettings settings, CancellationToken cancellationToken)
    {
        var format = settings.ResolveOutputFormat();
        using var interrupt = ShutdownSignal.LinkedTo(cancellationToken);
        try
        {
            interrupt.Token.ThrowIfCancellationRequested();
            var options = settings.ToPlanOptions();
            var git = GitRepository.Open(Directory.GetCurrentDirectory());
            var affectedConfiguration = AffectedConfiguration.Load(git.Root);
            var runner = new XunitV3Runner(git.Root, settings.Configuration, settings.Framework, affectedConfiguration.BuildArguments, affectedConfiguration.ImplicitReferencesOf)
            {
                Prebuilt = settings.NoBuild,
                HangLimits = settings.NoSpecHangWatchdog
                    ? null
                    : new SpecHangLimits(TimeSpan.FromSeconds(settings.SpecHangWarnSeconds), TimeSpan.FromSeconds(settings.SpecHangTimeoutSeconds))
            };
            var report = await new AffectedPlanner(git, runner).PlanAsync(options, interrupt.Token);
            AffectedReports.Write(report, settings.ReportDirectory);
            AffectedReports.WriteConsole(format, report);

            var exitCode = options.Mode == PlanMode.Merge && !options.ForceAll
                ? await UpdateMapsAsync(git, runner, settings, format, interrupt.Token)
                : await new AffectedRunner(runner, settings.Shard is null ? null : Shard.Parse(settings.Shard), affectedConfiguration.MaxFilterLength).RunAsync(report, settings.ResultsDirectory, interrupt.Token);
            interrupt.Token.ThrowIfCancellationRequested();
            return exitCode;
        }
        catch (OperationCanceledException) when (interrupt.Token.IsCancellationRequested)
        {
            return 130; // 128 + SIGINT
        }
        catch (Exception exception) when (exception is AffectedException or ArgumentException)
        {
            OutputFormatter.WriteError(format, exception.Message, errorCode: ExitCodes.ValidationErrorCode);
            return ExitCodes.ValidationError;
        }
    }

    static async Task<int> UpdateMapsAsync(GitRepository git, XunitV3Runner runner, AffectedRunSettings settings, string format, CancellationToken cancellationToken)
    {
        var updater = new MapUpdater(git, runner, new CoverageAttributor(runner, git, settings.Collector, settings.Parallelism));
        var projects = settings.Projects?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var result = await updater.UpdateAsync(settings.To, Path.Combine(settings.ResultsDirectory, "coverage"), projects, cancellationToken);
        OutputFormatter.WriteMessage(format, $"Coverage maps: {result.Written.Count} written, {result.Deleted.Count} deleted, {result.FailedProjects.Count} left alone because their tests failed.");
        return result.FailedProjects.Count == 0 ? ExitCodes.Success : ExitCodes.ServerError;
    }
}
