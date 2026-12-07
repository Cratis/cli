// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Cratis.Cli.Commands.Render;
using Cratis.Cli.Commands.Screenplay;
using Cratis.Cli.Commands.Specs;
using Cratis.Cli.Extensions;
using Cratis.Scene.Engine.Packages;
using Cratis.Scene.Screenplay.Forward;
using Cratis.Screenplay.Syntax;
using Cratis.Stage.Rendering.Cratis;

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// Verifies a model in a disposable sandbox and writes one report.
/// </summary>
public partial class RunCommand
{
    const int DefaultPort = 9090;
    const int DefaultWorkbenchPort = 35000;
    const int OutputTail = 20;

    static async Task<int> Verify(RunSettings settings, string format, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var timeout = settings.Timeout is > 0 ? settings.ReadinessTimeout ?? TimeSpan.FromSeconds(300) : TimeSpan.FromSeconds(300);

        var state = new VerifyState(settings, format);
        using var interrupt = ShutdownSignal.LinkedTo(cancellationToken);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(interrupt.Token);
        budget.CancelAfter(timeout);
        try
        {
            if (await state.Run("settings", () => VerifySettings(state, budget.Token), interrupt.Token, budget.Token) &&
                await state.Run("compile", () => VerifyCompile(state, budget.Token), interrupt.Token, budget.Token) &&
                await state.Run("admission", () => Task.FromResult(VerifyAdmission(state, budget.Token)), interrupt.Token, budget.Token))
            {
                await state.Run("ready", () => VerifyReady(state, budget.Token), interrupt.Token, budget.Token);
            }

            if (state.Ready)
            {
                await state.Run("specs", () => VerifySpecifications(state, budget.Token), interrupt.Token, budget.Token);
                await state.Run("smoke", () => RunVerificationSmoke.Run(state.Launch!.Endpoints.Api, settings, budget.Token), interrupt.Token, budget.Token);
            }
        }
        finally
        {
            // Cleanup runs however the steps ended, outside the budget and without the interrupt.
            await state.Stop();
            await state.Settle();
            if (state.SeedDirectory is { } directory) directory.Delete(true);
        }

        var report = state.Report(Stopwatch.GetElapsedTime(started), (int)timeout.TotalSeconds);
        RunVerificationOutput.Write(format, report);
        return report.ExitCode;
    }

    static async Task<VerifyStep> VerifySettings(VerifyState state, CancellationToken cancellationToken)
    {
        var settings = state.Settings;
        if (settings.SettingsError() is { } error) return VerifyStep.Failure("settings", ExitCodes.ValidationError, new("invalid-settings", error));

        // Verification always starts its sandbox detached, so that stopping it is explicit and confirmed, and never lets it stream into the report.
        settings.Detach = true;
        settings.Verbose = false;
        return settings.PackageSet is not null && await ResolveVerifyPackages(state, cancellationToken) is { } packageError ? packageError : new() { Name = "settings" };
    }

    static async Task<VerifyStep> VerifyCompile(VerifyState state, CancellationToken cancellationToken)
    {
        var input = RunInput.Resolve(state.Settings.Path ?? Directory.GetCurrentDirectory());
        if (input.Target is not { } target)
        {
            return VerifyStep.Failure("compile", ExitCodes.ValidationError, new("invalid-path", input.Error!));
        }

        state.Target = target;

        // The compiler cannot be cancelled, so the wait is: the deadline and interrupts are honored while it finishes on its own.
        return await state.Offload(() => CompileModel(state, target), cancellationToken);
    }

    static VerifyStep CompileModel(VerifyState state, FileSystemInfo target)
    {
        var settings = state.Settings;
        if (ExtensionsDeclared(target))
        {
            return VerifyStep.Failure("compile", ExitCodes.ValidationError, new("CLI-RUN-VERIFY-UNSUPPORTED", "--verify does not support models that use extensions yet"));
        }

        var (findings, application, scene) = RunProfileCheck.CompileAndCheck(target, state.Approved, settings.SampleData.IsSet);
        var validated = new ScreenplayValidation(RunVerifySettings.ApplicationIdentifier(target is FileInfo file ? Path.GetFileNameWithoutExtension(file.Name) : target.Name)).ValidateExecutable(target.FullName);
        var diagnostics = validated.Diagnostics.Select(Diagnostic).ToList();
        diagnostics.AddRange(findings.Select(Diagnostic).Where(finding => !diagnostics.Contains(finding)));
        state.Validated = validated;

        if (application?.Authentication is not null || application?.Onboarding is not null)
        {
            return VerifyStep.Failure("compile", ExitCodes.ValidationError, new("CLI-RUN-VERIFY-UNSUPPORTED", "--verify does not support models that declare authentication or onboarding yet"), VerifyDiagnostics.Of(diagnostics));
        }

        var failed = diagnostics.FirstOrDefault(diagnostic => diagnostic.Severity == "error");
        if (failed is not null || validated.Executable != true)
        {
            var error = failed is null ? new VerifyError("not-executable", "The model does not bind into an executable model") : new(failed.Code, failed.Message, failed.Location);
            return VerifyStep.Failure("compile", ExitCodes.ValidationError, error, VerifyDiagnostics.Of(diagnostics));
        }

        if (settings.SampleData.IsSet && PrepareVerifySeeds(state, application, scene, diagnostics) is { } seedError) return seedError with { Diagnostics = VerifyDiagnostics.Of(diagnostics) };
        return new() { Name = "compile", Diagnostics = VerifyDiagnostics.Of(diagnostics) };
    }

    static bool ExtensionsDeclared(FileSystemInfo target)
    {
        try
        {
            return ExtensionWorkspace.Load(ModelFolder(target)).References.Count > 0;
        }
        catch (InvalidDataException)
        {
            // The Stage reads the same files and reports what it cannot use.
            return false;
        }
    }

    static async Task<VerifyStep?> ResolveVerifyPackages(VerifyState state, CancellationToken cancellationToken)
    {
        var settings = state.Settings;
        var setFile = Path.GetFullPath(settings.PackageSet!);
        var read = await ApprovedPackageSetFile.Read(setFile, cancellationToken);
        if (read.Error is { } error)
        {
            return VerifyStep.Failure("settings", ExitCodes.ValidationError, new("package-set", error));
        }

        state.Approved = read.Set!;
        var resolved = StagePackageMounts.Resolve(setFile, state.Approved, settings.Packages);
        if (resolved.Error is { } mountError)
        {
            return VerifyStep.Failure("settings", ExitCodes.ValidationError, new("packages", mountError));
        }

        state.Packages = resolved.Mounts;
        return null;
    }

    static VerifyStep? PrepareVerifySeeds(VerifyState state, ApplicationSyntax? application, SceneApplication? scene, List<VerifyDiagnostic> diagnostics)
    {
        var settings = state.Settings;
        if (application is null || scene is null)
        {
            return VerifyStep.Failure("compile", ExitCodes.ValidationError, new("CLI-RUN-SAMPLE-DATA", "Sample data requires a model that compiles"));
        }

        var pack = string.IsNullOrWhiteSpace(settings.SampleData.Value) ? null : settings.SampleData.Value;
        var seeds = SampleDataSeeds.Create(application, scene, pack);
        if (seeds.Error is not null)
        {
            return VerifyStep.Failure("compile", ExitCodes.ValidationError, new("CLI-RUN-SAMPLE-DATA", seeds.Error));
        }

        diagnostics.AddRange(seeds.Warnings.Select(warning => new VerifyDiagnostic(
            "warning",
            "CLI-RUN-SAMPLE-DATA",
            warning.Message,
            warning.Location is { } location ? $"{location.Path ?? state.Target!.FullName}({location.Line},{location.Column})" : null)));
        state.SeedPlay = seeds.SeedPlay;
        return null;
    }

    static VerifyStep VerifyAdmission(VerifyState state, CancellationToken cancellationToken)
    {
        var validated = state.Validated!;
        if (validated.BindingCompilation is not { Success: true } bound)
        {
            return VerifyStep.Failure("admission", ExitCodes.ValidationError, new("not-bound", "The model did not bind, so Cratis target admission could not run")) with { Target = CratisRendering.TargetId };
        }

        var (_, admission) = CratisRenderAdmission.Check(bound, validated.AttachmentDiagnostics, cancellationToken);
        var diagnostics = VerifyDiagnostics.Of([.. admission.Select(Diagnostic)]);
        var first = admission.FirstOrDefault(diagnostic => diagnostic.Severity == ScreenplayDiagnosticSeverity.Error);
        if (first is null) return new() { Name = "admission", Target = CratisRendering.TargetId, Diagnostics = diagnostics };

        return VerifyStep.Failure("admission", ExitCodes.ValidationError, new(first.Code, first.Message, first.Location), diagnostics) with { Target = CratisRendering.TargetId };
    }

    static async Task<VerifyStep> VerifyReady(VerifyState state, CancellationToken cancellationToken)
    {
        var settings = state.Settings;
        if (settings.Port == DefaultPort || settings.WorkbenchPort == DefaultWorkbenchPort)
        {
            var (port, workbenchPort) = FreePorts();
            if (settings.Port == DefaultPort) settings.Port = port;
            if (settings.WorkbenchPort == DefaultWorkbenchPort) settings.WorkbenchPort = workbenchPort;
        }

        var launch = new RunLaunch(state.Target!, settings, state.Format)
        {
            Packages = state.Packages,
            Name = StageContainer.GenerateName(),
            Endpoints = StageEndpoints.For(settings.Port, settings.WorkbenchPort)
        };
        if (state.SeedPlay is not null)
        {
            state.SeedDirectory = Directory.CreateTempSubdirectory("cratis-run-");
            var seedFile = Path.Combine(state.SeedDirectory.FullName, "cratis-sample-data.play");
            await File.WriteAllTextAsync(seedFile, state.SeedPlay, cancellationToken);
            launch = launch with { SampleDataFile = seedFile };
        }

        state.Launch = launch;
        var session = await Start(launch, cancellationToken);
        if (session is null)
        {
            return VerifyStep.Failure("ready", ExitCodes.ConnectionError, new("docker-unavailable", "Failed to start Docker. Ensure Docker is installed and the 'docker' command is on your PATH"));
        }

        state.Session = session;
        if (!await session.WaitUntilReady(settings.Port, () => { }, cancellationToken)) return StartupFailure(state, session);

        state.Engine = session.RuntimeStatus?.Engine ?? launch.Engine;
        return await Admitted(state, session, cancellationToken);
    }

    static VerifyStep StartupFailure(VerifyState state, StageSession session)
    {
        if (session.RuntimeStatus is { IsUnsupported: true } refused)
        {
            VerifyDiagnostic[] items = [.. (refused.Issues ?? []).Select(state.Launch!.SourceLocation.Translate).Select(issue => Item(issue)), .. (refused.Refusals ?? []).Select(Item)];
            var first = items.Length == 0 ? null : items[0];
            return VerifyStep.Failure("ready", ExitCodes.ValidationError, new(first?.Code ?? "stage-refused", first?.Message ?? "The Stage refused the model", first?.Location), VerifyDiagnostics.Of(items));
        }

        var tail = session.Output.Tail(OutputTail);
        var message = session.Startup.Error ?? "The Stage container stopped before it was ready";
        return VerifyStep.Failure("ready", ExitCodes.ServerError, new("container-exited", tail.Count == 0 ? message : $"{message}{Environment.NewLine}{string.Join(Environment.NewLine, tail)}"));
    }

    static async Task<VerifyStep> Admitted(VerifyState state, StageSession session, CancellationToken cancellationToken)
    {
        // The status the Stage serves says what it refused without blocking. Older images do not send it, and are scanned through their admission report.
        if (session.RuntimeStatus?.Refusals is { } refusals)
        {
            var items = refusals.Select(Item).ToArray();
            return items.Length == 0
                ? new() { Name = "ready", Warnings = [] }
                : VerifyStep.Failure("ready", ExitCodes.ValidationError, new(items[0].Code, items[0].Message, items[0].Location), VerifyDiagnostics.Of(items));
        }

        var entries = await StageAdmissionReport.Read(new Uri($"{state.Launch!.Endpoints.Api}/stage/semantic/admission"), cancellationToken);
        if (entries is null)
        {
            return VerifyStep.Failure("ready", ExitCodes.ServerError, new("admission-unavailable", "The Stage's admission report could not be read, so the model cannot be called admitted"));
        }

        var unsupported = entries.Where(entry => entry.IsUnsupported)
            .Select(entry => Item(state.Launch.SourceLocation.Translate(new StageRuntimeIssue(entry.Capability ?? entry.Kind ?? "model", entry.Artifact ?? "model", entry.Details ?? "unsupported") { Location = entry.Location }), entry.Code))
            .ToArray();
        return unsupported.Length == 0
            ? new() { Name = "ready", Warnings = [] }
            : VerifyStep.Failure("ready", ExitCodes.ValidationError, new(unsupported[0].Code, unsupported[0].Message, unsupported[0].Location), VerifyDiagnostics.Of(unsupported));
    }

    static VerifyDiagnostic Item(StageRuntimeIssue issue, string? code = null) =>
        new("error", CodeOf(code ?? issue.Details, "stage-refusal"), StageDisplay.Text(issue.Details), issue.SourceLocation ?? issue.Artifact, issue.Artifact);

    static VerifyDiagnostic Item(StageRuntimeRefusal refusal) =>
        new("error", CodeOf(refusal.Details, "stage-refusal"), StageDisplay.Text($"{refusal.Kind} {refusal.DisplayName}: {refusal.Details}"), StageDisplay.Text(refusal.Artifact), StageDisplay.Text(refusal.Capability));

    static string CodeOf(string text, string fallback)
    {
        var prefix = text.Split(':', 2)[0];
        return prefix.Length is > 0 and <= 40 && !prefix.Contains(' ', StringComparison.Ordinal) ? StageDisplay.Text(prefix) : fallback;
    }

    static async Task<VerifyStep> VerifySpecifications(VerifyState state, CancellationToken cancellationToken)
    {
        SpecificationReport report;
        try
        {
            report = (await state.Offload(() => SpecificationRun.Of(state.Target!.FullName, null, cancellationToken), cancellationToken)).Report;
        }
        catch (Exception exception) when (ScreenplayModelSource.IsReadFailure(exception))
        {
            return VerifyStep.Failure("specs", ExitCodes.ValidationError, new("model-read-refused", exception.Message));
        }

        var diagnostics = VerifyDiagnostics.Of([.. report.Diagnostics.Select(diagnostic => new VerifyDiagnostic(diagnostic.Severity.ToLowerInvariant(), diagnostic.Code, diagnostic.Message, diagnostic.Location is { } location ? $"{location.Path}({location.Line},{location.Column})" : null))]);
        var failures = report.Results.Where(result => string.Equals(result.Outcome, SpecificationOutcome.Failed, StringComparison.Ordinal)).Select(result => new VerifySpecificationFailure(result.Address, result.Failures)).ToArray();
        var step = new VerifyStep
        {
            Name = "specs",
            Outcome = report.Outcome,
            Selected = report.Selected,
            PassedCount = report.Passed,
            FailedCount = report.Failed,
            Unsupported = report.Unsupported,
            Failures = failures,
            Diagnostics = diagnostics
        };

        if (string.Equals(report.Outcome, SpecificationOutcome.Passed, StringComparison.Ordinal) || string.Equals(report.Outcome, SpecificationOutcome.Nothing, StringComparison.Ordinal)) return step;
        if (string.Equals(report.Outcome, SpecificationOutcome.Failed, StringComparison.Ordinal))
        {
            var first = failures.Length == 0 ? null : failures[0];
            var message = first is null ? "A specification failed" : $"{first.Address}: {(first.Failures.Count == 0 ? "failed" : first.Failures[0])}";
            return step with { Status = VerifyStep.Failed, ExitCode = ExitCodes.NotFound, Error = new("spec-failed", message) };
        }

        return step with { Status = VerifyStep.Failed, ExitCode = ExitCodes.Inconclusive, Error = new("specs-inconclusive", $"The specifications could not be evaluated: the outcome is {report.Outcome}") };
    }

    static VerifyDiagnostic Diagnostic(ScreenplayDiagnostic diagnostic) =>
        new(ScreenplayDiagnosticsWriter.LabelFor(diagnostic.Severity), diagnostic.Code, diagnostic.Message, diagnostic.Location, diagnostic.Subject);

    static (int Port, int WorkbenchPort) FreePorts()
    {
        using var first = new TcpListener(IPAddress.Loopback, 0);
        using var second = new TcpListener(IPAddress.Loopback, 0);
        first.Start();
        second.Start();
        return (((IPEndPoint)first.LocalEndpoint).Port, ((IPEndPoint)second.LocalEndpoint).Port);
    }
}
