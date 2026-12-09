// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Diagnostics;
using Cratis.Cli.Commands.Environments;
using Cratis.Cli.Commands.Render;
using Cratis.Cli.Commands.Screenplay;
using Cratis.Environments;
using Cratis.Environments.Secrets;
using Cratis.Scene.Engine.Packages;
using Cratis.Scene.Screenplay.Forward;
using Cratis.Screenplay.Syntax;

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// Runs a Screenplay (.play) file, or the Screenplay files in a folder, in a local Stage sandbox using Docker.
/// </summary>
[LlmDescription("Runs a Screenplay (.play) file, or a folder's Screenplay files, in a local Stage sandbox via Docker. Defaults to the current folder, searched recursively. Only the selected file or folder is mounted, read-only - a file's parent folder never is. Errors before starting Docker for a missing path, a file without the .play extension, a folder without .play files, a path containing a colon, or a ui profile naming a package the Stage neither ships nor was approved to render with --package-set (CLI-RENDER-007). The Stage API (default port 9090) and the Chronicle Workbench (default port 35000) are published on the host. The container's output is hidden while it starts; progress is reported until the Stage answers, and the command keeps running until stopped. A model that declares authentication runs behind AuthProxy: the command resolves the environment (default development, -e or --environment to choose) before starting Docker and exits 5 listing the keys it lacks, never their values; otherwise it starts the Stage on a per-run Docker network with cratis/authproxy in front of it, and AuthProxy (default port 8080) is the address to open. A model that declares onboarding also starts one cratis/ante and its MongoDB, with the model's legal terms files mounted, and writes onboarding emails as .eml files to .cratis/local/mail unless the environment names a mail server. Secrets reach the containers only as files in a temporary folder only you can read, deleted when the command ends. A refused model exits 5 with refusals grouped by kind into Fix your model, Not supported by this engine yet and Ignored by this engine; --verbose lists every refusal, and JSON output carries every issue plus the groups. A model with extension systems is admitted first: every extension must be pinned in screenplay.lock and its publisher allowed in .cratis/extensions.json, or nothing starts (exit 5). Settings and secrets come from the selected environment (systems.<System>.<setting> and secrets.<Name>; list what is missing with cratis config --requires <model>), are handed to the Stage as configuration, and secrets only through a file readable by the user that is deleted when the run ends. Missing values exit with 5 and name keys, never values. Stage pulls packages by digest into a cache that survives runs and starts each backend in its tier when first needed. A folder is required, not a single file.")]
[CommandEffect(CommandEffect.Local)]
[CliCommand("run", "Run a Screenplay (.play) file, or the Screenplay files in a folder, in a local Stage sandbox")]
[CliExample("run")]
[CliExample("run", "./screenplays")]
[CliExample("run", "./screenplays/invoicing.play")]
[CliExample("run", "./screenplays", "--engine", "eventmodel")]
[CliExample("run", "--port", "9191")]
[CliExample("run", "./screenplays", "--sample-data")]
[CliExample("run", "./screenplays", "--sample-data", "demo")]
[CliExample("run", "./screenplays", "--package-set", "./approved-packages.json")]
[CliExample("run", "./screenplays", "--package-set", "./approved-packages.json", "--packages", "./node_modules")]
[CliExample("run", "./screenplays", "-e", "staging")]
[CliExample("run", "./screenplays", "--auth-port", "8090", "--lobby-port", "8091")]
[CliExample("run", "./screenplays", "--detach", "--output", "json")]
[CliExample("run", "./screenplays", "--verify", "-o", "json")]
[LlmOption("--tag", "string", "The cratis/stage image tag to run (default: the Stage version this CLI renders with).")]
[LlmOption("--stage-setting", "string[]", "Repeatable Stage configuration KEY=VALUE, for example Sandbox:Users=true. Colon-separated keys relative to Stage; mapped to Stage__ environment variables. Not for secrets. Modeled users in Docker also need Sandbox:UsersAllowRemote=true; incompatible with AuthProxy.")]
[LlmOption("--engine", "string", "Stage runtime engine: semantic (default) or eventmodel (explicit fallback), case-insensitive. A refused model exits without switching engines.")]
[LlmOption("--port", "int", "Host port to publish the Stage API on (default: 9090).")]
[LlmOption("--workbench-port", "int", "Host port to publish the Chronicle Workbench on (default: 35000).")]
[LlmOption("--package-set", "string", "Approved package set (JSON) naming custom runtime packages the ui profile may use. The Stage loads them at runtime from their browser builds.")]
[LlmOption("--packages", "string", "Folder holding a folder per approved package, named by its npm name (default: the folder the package set is in).")]
[LlmOption("--environment", "string", "Environment to run with (alias -e): the values for the model's identity providers and mail server. Default: development. Only read when the model declares authentication.")]
[LlmOption("--auth-port", "int", "Host port to publish AuthProxy on when the model declares authentication (default: 8080). This is the application's address.")]
[LlmOption("--lobby-port", "int", "Host port the onboarding lobby is reached on when the model declares onboarding (default: 8081).")]
[LlmOption("--authproxy-tag", "string", "The cratis/authproxy image tag to run when the model declares authentication (default: latest).")]
[LlmOption("--ante-tag", "string", "The ghcr.io/cratis/ante image tag to run when the model declares onboarding (default: 1.6.0).")]
[LlmOption("--verbose", "bool", "Stream the container's output instead of showing startup progress.")]
[LlmOption("--detach", "bool", "Wait until the Stage is ready, print its addresses and the container name, and exit with the sandbox left running; stop it with 'cratis stop'. Refused for models with authentication, onboarding, extensions or --sample-data.")]
[LlmOption("--verify", "bool", "Verify the model in a disposable sandbox and write exactly one JSON report (schema cratis.run.verify/1): compile, Cratis target admission, Stage ready with no refused artifacts, specs, an optional command and query call, and the cleanup outcome. Exit 0 passed, 1 a missing package set or a defect, 2 Docker unavailable, 3 sandbox failure or timeout, 5 model refused, 8 inconclusive or interrupted.")]
[LlmOption("--verify-command", "string", "With --verify, call this command once on the running Stage (a name from /stage/routes).")]
[LlmOption("--verify-args", "string", "With --verify-command, the JSON object sent as the command body (default: {}).")]
[LlmOption("--verify-query", "string", "With --verify, call this query once on the running Stage (a name from /stage/routes).")]
[LlmOption("--verify-params", "string", "With --verify-query, a JSON object of scalar values sent as the query string.")]
[LlmOption("--timeout", "int", "Seconds to wait for the Stage to become ready before stopping it and exiting with a server error (default: 300 with --detach; foreground runs wait indefinitely unless set). With --detach, pulling the image is not counted.")]
[LlmOption("--sample-data", "string", "Seed user-authored sample data into the disposable semantic sandbox. Optional PACK overrides profile bindings and active pack; omitted PACK uses them. Scalar projections only; collection properties remain empty (Cratis/Screenplay#1000). Does not change rendered production applications.")]
[LlmOption("--min-severity", "string", ScreenplayDiagnosticSettings.SeverityDescription)]
public partial class RunCommand : AsyncCommand<RunSettings>
{
    /// <summary>
    /// How long to wait for the container to go away on its own after the command is interrupted, before
    /// stopping it explicitly.
    /// </summary>
    static readonly TimeSpan _stopGrace = TimeSpan.FromSeconds(3);

    /// <summary>
    /// How long to give Docker to stop and remove the container after the command is interrupted.
    /// </summary>
    static readonly TimeSpan _stopTimeout = StageSandboxes.DefaultStopTimeout;

    readonly IPassphraseSource _passphrase;
    readonly Func<DirectoryInfo> _createRunDirectory;
    readonly Func<StageExtensions, string, CancellationToken, Task<StageExtensionFiles>> _writeExtensions;

    /// <summary>Initializes a new instance of the <see cref="RunCommand"/> class.</summary>
    public RunCommand()
        : this(EnvironmentCommandSupport.Passphrase(creating: false), (plan, directory, token) => plan.Write(directory, token))
    {
    }

    internal RunCommand(IPassphraseSource passphrase, Func<StageExtensions, string, CancellationToken, Task<StageExtensionFiles>> writeExtensions, Func<DirectoryInfo>? createRunDirectory = null)
    {
        _passphrase = passphrase;
        _writeExtensions = writeExtensions;
        _createRunDirectory = createRunDirectory ?? RunStackFiles.CreateRunDirectory;
    }

    /// <inheritdoc/>
    public override async Task<int> ExecuteAsync(CommandContext context, RunSettings settings, CancellationToken cancellationToken)
    {
        var format = settings.ResolveOutputFormat();
        if (settings.Verify) return await Verify(settings, format, cancellationToken);

        var input = RunInput.Resolve(settings.Path ?? Directory.GetCurrentDirectory());

        if (input.Target is not { } target)
        {
            OutputFormatter.WriteError(format, input.Error!, "Pass a .play file or a folder that contains one or more .play files, or run this command from such a folder", ExitCodes.ValidationErrorCode);
            return ExitCodes.ValidationError;
        }

        if (!ArgumentsSupported(settings, target, format)) return ExitCodes.ValidationError;

        var (approved, packages, packageExitCode) = await ResolvePackages(settings, format, cancellationToken);
        if (packageExitCode != ExitCodes.Success) return packageExitCode;

        // Refuse an extension the lock does not pin or the allow-list does not cover before compiling the model.
        var admitted = await RunExtensions.Admit(settings, ModelFolder(target), target is DirectoryInfo, format, _passphrase, cancellationToken);
        if (admitted.ExitCode != ExitCodes.Success) return admitted.ExitCode;

        // The profile is resolved before Docker starts: a package neither shipped nor approved would otherwise start a
        // container that renders a placeholder where the package's component belongs.
        var (findings, application, scene) = RunProfileCheck.CompileAndCheck(target, approved, settings.SampleData.IsSet);
        var launch = new RunLaunch(target, settings, format);
        string? seedPlay;
        using (var diagnostics = settings.Diagnostics(format))
        {
            if (!ProfileAllowed(launch, application, findings, diagnostics)) return ExitCodes.ValidationError;
            var seeds = PrepareSeeds(launch, application, scene, diagnostics);
            if (seeds.ExitCode != ExitCodes.Success) return seeds.ExitCode;
            seedPlay = seeds.SeedPlay;
        }

        // A model with authentication runs behind AuthProxy, with the values of an environment. Those are resolved, and their absence reported, before Docker starts.
        var stageName = StageContainer.GenerateName();
        launch = launch with { Packages = packages, Name = stageName };
        var stackPreparation = await PrepareStack(launch, application, admitted, cancellationToken);
        if (stackPreparation.ExitCode != ExitCodes.Success) return stackPreparation.ExitCode;

        try
        {
            launch = launch with
            {
                Stack = stackPreparation.Stack,
                RunDirectory = stackPreparation.Directory?.FullName,
                Extensions = stackPreparation.Extensions,
                Endpoints = StageEndpoints.For(settings.Port, settings.WorkbenchPort)
            };
            RunOutput.WriteHeader(format, target.FullName, launch.Endpoints, launch.Stack);
            using var interrupt = ShutdownSignal.LinkedTo(cancellationToken);
            return await RunWithSeeds(launch, seedPlay, interrupt.Token);
        }
        finally
        {
            if (stackPreparation.Directory is { } directory) RunStackFiles.Delete(directory.FullName);
        }
    }

    static bool ProfileAllowed(RunLaunch launch, ApplicationSyntax? application, IReadOnlyList<ScreenplayDiagnostic> findings, ScreenplayDiagnosticOutput diagnostics)
    {
        var (_, settings, format) = launch;
        if (findings.Count > 0)
        {
            diagnostics.Write(findings);
            WriteProfileRefusal(format, findings);
            return false;
        }

        return RunDetach.Allowed(settings, application, format);
    }

    static bool ArgumentsSupported(RunSettings settings, FileSystemInfo target, string format) =>
        SampleEngineSupported(settings, format) && RunDetach.AllowedBeforeAdmission(settings, ModelFolder(target), format);

    static bool SampleEngineSupported(RunSettings settings, string format)
    {
        if (!settings.SampleData.IsSet || settings.Engine != "eventmodel") return true;
        OutputFormatter.WriteError(format, "--sample-data requires --engine semantic; the eventmodel fallback cannot apply sandbox seeds", "Use --engine semantic", ExitCodes.ValidationErrorCode);
        return false;
    }

    static async Task<(ApprovedPackageSet Approved, StagePackageMounts? Mounts, int ExitCode)> ResolvePackages(RunSettings settings, string format, CancellationToken cancellationToken)
    {
        var approved = ApprovedPackageSet.Empty;
        StagePackageMounts? packages = null;
        if (settings.PackageSet is null && settings.Packages is not null)
        {
            OutputFormatter.WriteError(format, "--packages needs --package-set", "Pass the approved package set document the packages are listed in", ExitCodes.ValidationErrorCode);
            return (approved, packages, ExitCodes.ValidationError);
        }

        if (settings.PackageSet is not null)
        {
            var setFile = Path.GetFullPath(settings.PackageSet);
            var read = await ApprovedPackageSetFile.Read(setFile, cancellationToken);
            if (read.Error is { } error)
            {
                OutputFormatter.WriteError(format, error, ApprovedPackageSetFile.Hint, read.NotFound ? ExitCodes.NotFoundCode : ExitCodes.ValidationErrorCode);
                return (approved, packages, read.NotFound ? ExitCodes.NotFound : ExitCodes.ValidationError);
            }

            approved = read.Set!;
            var resolved = StagePackageMounts.Resolve(setFile, approved, settings.Packages);
            if (resolved.Error is { } mountError)
            {
                OutputFormatter.WriteError(format, mountError, "Point --packages at the folder that holds a folder for each approved package, named by its npm name", ExitCodes.ValidationErrorCode);
                return (approved, packages, ExitCodes.ValidationError);
            }

            packages = resolved.Mounts;
        }

        return (approved, packages, ExitCodes.Success);
    }

    static void WriteProfileRefusal(string format, IReadOnlyList<ScreenplayDiagnostic> findings)
    {
        var unknownPackage = findings.Any(_ => string.Equals(_.Code, SceneProfileResolution.UnknownPackageCode, StringComparison.Ordinal));
        OutputFormatter.WriteError(
            format,
            unknownPackage
                ? $"Nothing was started - the ui profile asks for something the Stage cannot render ({findings.Count} error(s))"
                : $"Nothing was started - the application shell does not compile ({findings.Count} error(s))",
            unknownPackage
                ? "Approve a custom runtime package with --package-set (and --packages for its browser build), or use only core, scene.web and Cratis.Components"
                : "Fix the navigation, toolbar or sample data reported above; `cratis screenplay validate` reports the same codes",
            ExitCodes.ValidationErrorCode);
    }

    static (string? SeedPlay, int ExitCode) PrepareSeeds(RunLaunch launch, ApplicationSyntax? application, SceneApplication? scene, ScreenplayDiagnosticOutput diagnostics)
    {
        var settings = launch.Settings;
        var format = launch.Format;
        var target = launch.Target;
        string? seedPlay = null;
        if (settings.SampleData.IsSet)
        {
            if (application is null || scene is null)
            {
                OutputFormatter.WriteError(format, "Sample data requires a model that compiles", "Run cratis screenplay validate on the model", ExitCodes.ValidationErrorCode);
                return (null, ExitCodes.ValidationError);
            }

            var pack = string.IsNullOrWhiteSpace(settings.SampleData.Value) ? null : settings.SampleData.Value;
            var seeds = SampleDataSeeds.Create(application, scene, pack);
            if (seeds.Error is not null)
            {
                OutputFormatter.WriteError(format, seeds.Error, "Choose a user-authored sample data pack", ExitCodes.ValidationErrorCode);
                return (null, ExitCodes.ValidationError);
            }

            diagnostics.Write(seeds.Warnings.Select(warning => new ScreenplayDiagnostic(
                ScreenplayDiagnosticSeverity.Warning,
                "CLI-RUN-SAMPLE-DATA",
                warning.Message,
                warning.Location is { } location ? $"{location.Path ?? target.FullName}({location.Line},{location.Column})" : null)));
            seedPlay = seeds.SeedPlay;
        }

        return (seedPlay, ExitCodes.Success);
    }

    static bool NeedsStackPreparation(ApplicationSyntax? application, bool extensions) =>
        application is not null && (application.Authentication is not null || extensions);

    static async Task<StackPreparation> PrepareRunFiles(RunLaunch launch, ApplicationSyntax application, RunEnvironment environment, DirectoryInfo runDirectory, CancellationToken cancellationToken)
    {
        try
        {
            var mailFolder = Path.Combine(environment.ProjectRoot, ".cratis", "local", "mail");
            var stackInput = new RunStackInput(application, environment, launch.Settings, ModelFolder(launch.Target), runDirectory.FullName, launch.Name!, mailFolder, AttestationKey.Generate(launch.Name!), HostUser.Current());
            var stack = RunStackPlanner.Plan(stackInput);
            await RunStackFiles.Write(runDirectory.FullName, stack, cancellationToken);
            if (stack.MailFolder is not null)
            {
                RunStackFiles.CreateMailFolder(environment.ProjectRoot);
            }

            return new(stack, runDirectory, ExitCodes.Success);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return RunFilesRefusal(launch.Format, exception);
        }
    }

    static StackPreparation RunFilesRefusal(string format, Exception exception)
    {
        OutputFormatter.WriteError(format, exception.Message, "Nothing was started - fix the model's file references", ExitCodes.ValidationErrorCode);
        return new(null, null, ExitCodes.ValidationError);
    }

    static async Task<int> RunWithSeeds(RunLaunch launch, string? seedPlay, CancellationToken cancellationToken)
    {
        DirectoryInfo? seedDirectory = null;
        try
        {
            string? sampleDataFile = null;
            if (seedPlay is not null)
            {
                seedDirectory = Directory.CreateTempSubdirectory("cratis-run-");
                sampleDataFile = Path.Combine(seedDirectory.FullName, "cratis-sample-data.play");
                await File.WriteAllTextAsync(sampleDataFile, seedPlay, cancellationToken);
            }

            return await RunStage(launch with { SampleDataFile = sampleDataFile }, cancellationToken);
        }
        finally
        {
            seedDirectory?.Delete(true);
        }
    }

    static async Task<int> RunStage(RunLaunch launch, CancellationToken cancellationToken)
    {
        var format = launch.Format;
        if (cancellationToken.IsCancellationRequested) return ExitCodes.Success;

        if (!await StageRestart.Prepare(launch, ModelFolder(launch.Target), cancellationToken)) return ExitCodes.ServerError;
        if (cancellationToken.IsCancellationRequested) return ExitCodes.Success;

        var (host, hostExitCode) = await PrepareHost(launch, cancellationToken);
        if (hostExitCode != ExitCodes.Success) return hostExitCode;

        StageSession? session = null;
        try
        {
            session = await Start(launch, cancellationToken);
            if (session is null)
            {
                OutputFormatter.WriteError(format, "Failed to start Docker", "Ensure Docker is installed and the 'docker' command is on your PATH", ExitCodes.ConnectionErrorCode);
                return ExitCodes.ConnectionError;
            }

            return await Serve(session, host, launch, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            await HandleCancellation(session, host, format);
            return ExitCodes.Success;
        }
        finally
        {
            session?.Dispose();

            // Everything the run created goes with it: the containers, the network and the files that held the environment's values.
            if (host is not null) await host.Stop(session);
        }
    }

    static async Task<int> Serve(StageSession session, RunStackHost? host, RunLaunch launch, CancellationToken cancellationToken)
    {
        try
        {
            return await StartStage(session, host, launch, cancellationToken) ?? await ServeReady(session, host, launch, cancellationToken);
        }
        catch (Exception) when (launch.Settings.Detach)
        {
            // A detached container outlives this command, so one the run could not carry through must not be left behind.
            await session.Stop();
            throw;
        }
    }

    static async Task<int> ServeReady(StageSession session, RunStackHost? host, RunLaunch launch, CancellationToken cancellationToken)
    {
        var settings = launch.Settings;
        var warnings = await StageAdmissionWarnings.Fetch(new Uri($"{launch.Endpoints.Api}/stage/semantic/admission"), cancellationToken);
        RunOutput.WriteReady(launch.Format, new(session.Startup, launch.Target.FullName, launch.Endpoints, session.RuntimeStatus?.Engine, session.RuntimeStatus?.Notes, launch.Stack, settings.Detach ? session.Name : null) { Warnings = [.. warnings.Select(launch.SourceLocation.Translate)], Refusals = session.RuntimeStatus?.Refusals ?? [] }, settings.Verbose);
        if (!settings.Detach) return await WaitForRunExit(session, host, launch.Format, cancellationToken);

        session.Detach();
        return ExitCodes.Success;
    }

    static async Task HandleCancellation(StageSession? session, RunStackHost? host, string format)
    {
        // A Ctrl+C from a terminal reaches the Docker client too, and stops and removes the container on
        // its own more often than not - but a plain kill only reaches this process, and even a Ctrl+C races
        // the client's own teardown, so what follows confirms the container rather than assuming it.
        RunOutput.WriteStopping(format);
        if (ClientOwnsSandbox(session, host) && !await WaitForStop(session!))
        {
            RunOutput.WriteStopTimedOut(format, _stopTimeout);
        }
    }

    static bool ClientOwnsSandbox(StageSession? session, RunStackHost? host) => session is not null && host is null;

    static async Task<(RunStackHost? Host, int ExitCode)> PrepareHost(RunLaunch launch, CancellationToken cancellationToken)
    {
        if (launch.Stack is null) return (null, ExitCodes.Success);
        var (prepared, error) = await RunStackHost.CreateNetwork(launch.Stack, launch.RunDirectory!, cancellationToken);
        if (prepared is not null) return (prepared, ExitCodes.Success);
        OutputFormatter.WriteError(launch.Format, error!, "Ensure Docker is installed, running and the 'docker' command is on your PATH", ExitCodes.ConnectionErrorCode);
        return (null, ExitCodes.ConnectionError);
    }

    static async Task<int?> StartStage(StageSession session, RunStackHost? host, RunLaunch launch, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (launch.Settings.ReadinessTimeout is { } limit) timeout.CancelAfter(limit);
        try
        {
            if (!await WaitUntilReady(session, launch.Settings, launch.Format, timeout.Token))
            {
                return await ReportStartupFailure(session, launch);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return await ReportStartupTimeout(session, launch);
        }

        if (host is not null && !await StartStack(host, launch.Settings, launch.Format, cancellationToken))
        {
            return ExitCodes.ServerError;
        }

        return null;
    }

    static async Task<int> ReportStartupTimeout(StageSession session, RunLaunch launch)
    {
        var stopped = await WaitForStop(session);
        OutputFormatter.WriteError(launch.Format, $"The Stage was not ready within {launch.Settings.ReadinessTimeout?.TotalSeconds:F0} seconds", "Raise --timeout, or run again with --verbose to see the container's output", ExitCodes.ServerErrorCode);
        if (!stopped) RunOutput.WriteStopTimedOut(launch.Format, _stopTimeout);
        return ExitCodes.ServerError;
    }

    static async Task<int> ReportStartupFailure(StageSession session, RunLaunch launch)
    {
        if (session.RuntimeStatus is { IsUnsupported: true } refused)
        {
            RunOutput.WriteRefusal(launch.Format, refused with { Issues = refused.Issues?.Select(launch.SourceLocation.Translate).ToArray() }, launch.Settings);
            if (!await WaitForStop(session)) RunOutput.WriteStopTimedOut(launch.Format, _stopTimeout);
            return ExitCodes.ValidationError;
        }

        // Wait for all output before reporting the failure. In detached mode this is the log follower,
        // so its exit does not mean the container stopped with it.
        await session.WaitForExit(CancellationToken.None);
        RunOutput.WriteFailure(launch.Format, session);
        if (launch.Settings.Detach && !await WaitForStop(session))
        {
            RunOutput.WriteStopTimedOut(launch.Format, _stopTimeout);
        }
        return ExitCodes.ServerError;
    }

    static async Task<int> WaitForRunExit(StageSession session, RunStackHost? host, string format, CancellationToken cancellationToken)
    {
        if (host is null)
        {
            await session.WaitForExit(cancellationToken);
            return ExitCodeFor(session, format);
        }

        await Task.WhenAny(session.WaitForExit(cancellationToken), host.WaitForAnyExit(cancellationToken));
        if (session.HasExited)
        {
            await session.WaitForExit(cancellationToken);
            return ExitCodeFor(session, format);
        }

        RunOutput.WriteStackFailure(format, host);
        return ExitCodes.ServerError;
    }

    static async Task<bool> StartStack(RunStackHost host, RunSettings settings, string format, CancellationToken cancellationToken)
    {
        var echo = settings.Verbose && !string.Equals(format, OutputFormats.Json, StringComparison.Ordinal) && !string.Equals(format, OutputFormats.JsonCompact, StringComparison.Ordinal);
        if (host.Start(echo, capture: true) && await WaitUntilStackReady(host, settings, format, cancellationToken))
        {
            return true;
        }

        RunOutput.WriteStackFailure(format, host);
        return false;
    }

    static async Task<bool> WaitUntilStackReady(RunStackHost host, RunSettings settings, string format, CancellationToken cancellationToken)
    {
        if (settings.Verbose || !string.Equals(format, OutputFormats.Table, StringComparison.Ordinal))
        {
            return await host.WaitUntilReady(() => { }, cancellationToken);
        }

        return await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .SpinnerStyle(new Style(OutputFormatter.Accent))
            .StartAsync("Starting AuthProxy...", async _ => await host.WaitUntilReady(() => { }, cancellationToken));
    }

    static string ModelFolder(FileSystemInfo target) => target is DirectoryInfo directory ? directory.FullName : Path.GetDirectoryName(target.FullName)!;

    static async Task<StageSession?> Start(RunLaunch launch, CancellationToken cancellationToken)
    {
        var settings = launch.Settings;
        var name = launch.Name ?? StageContainer.GenerateName();
        var modelMount = launch.SampleDataFile is null ? StageContainer.MountPath : $"{StageContainer.MountPath}/model";
        var extensionArguments = launch.Extensions?.Plan.BuildArguments(launch.Extensions.Files, modelMount);
        var options = new StageRunOptions(launch.Target.FullName, settings.Tag, settings.Port, settings.WorkbenchPort, name, launch.Packages, launch.Engine, launch.SampleDataFile, launch.Stack?.Stage, extensionArguments, settings.Detach, settings.StageSettings);
        var arguments = launch.Target is FileInfo
            ? StageContainer.BuildRunArgumentsForFile(options)
            : StageContainer.BuildRunArguments(options);
        arguments = StageContainer.BindStandalonePorts(arguments, settings.AllowRemote, launch.Stack?.Stage);

        try
        {
            var format = settings.ResolveOutputFormat();
            var captureOutput = !settings.Verbose || string.Equals(format, OutputFormats.Json, StringComparison.Ordinal) || string.Equals(format, OutputFormats.JsonCompact, StringComparison.Ordinal);
            var image = $"{StageContainer.Image}:{settings.Tag}";
            return settings.Detach
                ? await StageSession.StartDetached(name, image, arguments, captureOutput, cancellationToken)
                : StageSession.Start(name, image, arguments, captureOutput);
        }
        catch (Win32Exception)
        {
            return null;
        }
    }

    static async Task<bool> WaitUntilReady(StageSession session, RunSettings settings, string format, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();

        if (settings.Verbose || !string.Equals(format, OutputFormats.Table, StringComparison.Ordinal))
        {
            return await session.WaitUntilReady(settings.Port, () => { }, cancellationToken);
        }

        return await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .SpinnerStyle(new Style(OutputFormatter.Accent))
            .StartAsync(
                RunOutput.StatusText(session.Startup, TimeSpan.Zero),
                async ctx => await session.WaitUntilReady(
                    settings.Port,
                    () => ctx.Status(RunOutput.StatusText(session.Startup, Stopwatch.GetElapsedTime(started))),
                    cancellationToken));
    }

    static async Task<bool> WaitForStop(StageSession session)
    {
        // A Ctrl+C from a terminal reaches the Docker client too, so give that a moment to take the container
        // down on its own before asking Docker to do it.
        await Exits(session, _stopGrace);

        // Asked unconditionally, because the client exiting does not mean the container did. It is a different
        // process from the container it started, and it can go away while the sandbox keeps running - which is
        // how a run could report a clean stop and leave a container up, holding the port the next run wants.
        // Stopping one that is already gone is not an error.
        return await session.Stop(_stopTimeout - _stopGrace);
    }

    static async Task<bool> Exits(StageSession session, TimeSpan within)
    {
        try
        {
            await session.WaitForExit(CancellationToken.None).WaitAsync(within, CancellationToken.None);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    static int ExitCodeFor(StageSession session, string format)
    {
        if (session.ExitCode == 0) return ExitCodes.Success;

        // A Stage already listening on the port can answer readiness probes before Docker reports the bind failure.
        if (session.Startup.HasPortConflict) RunOutput.WriteFailure(format, session);
        return ExitCodes.ServerError;
    }

    async Task<StackPreparation> PrepareStack(RunLaunch launch, ApplicationSyntax? application, RunExtensionAdmitted admitted, CancellationToken cancellationToken)
    {
        var target = launch.Target;
        var format = launch.Format;
        var extensions = RunExtensions.Names(application);
        if (!NeedsStackPreparation(application, extensions)) return new(null, null, ExitCodes.Success);

        var (environment, requirements, environmentResult) = await ResolveEnvironment(launch, application!, extensions, cancellationToken);
        if (environmentResult != ExitCodes.Success) return new(null, null, environmentResult);

        if (environment!.Missing.Count > 0)
        {
            RunOutput.WriteMissingKeys(format, environment, target.FullName);
            return new(null, null, ExitCodes.ValidationError);
        }

        DirectoryInfo? directory = null;
        var handedOff = false;
        try
        {
            directory = _createRunDirectory();
            var stack = application!.Authentication is null
                ? new StackPreparation(null, directory, ExitCodes.Success)
                : await PrepareRunFiles(launch, application, environment, directory, cancellationToken);
            if (stack.ExitCode == ExitCodes.Success && extensions)
            {
                stack = await PrepareExtensions(launch, stack, new(requirements!, environment, admitted), cancellationToken);
            }

            handedOff = stack.ExitCode == ExitCodes.Success;
            return stack;
        }
        catch (Exception exception) when (directory is null && exception is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return RunFilesRefusal(format, exception);
        }
        finally
        {
            if (!handedOff && directory is not null) RunStackFiles.Delete(directory.FullName);
        }
    }

    async Task<(RunEnvironment? Environment, ModelRequirements? Requirements, int ExitCode)> ResolveEnvironment(RunLaunch launch, ApplicationSyntax application, bool extensions, CancellationToken cancellationToken)
    {
        RunEnvironment? environment = null;
        ModelRequirements? requirements = null;
        var settings = launch.Settings;
        var exitCode = await EnvironmentCommandSupport.Run(launch.Format, async () =>
        {
            requirements = extensions ? ModelRequirements.Read(launch.Target.FullName) : null;
            environment = await RunEnvironment.Resolve(application, ModelFolder(launch.Target), settings.SelectedEnvironmentName ?? settings.EnvironmentShort, _passphrase, cancellationToken, requirements?.Requirements);
            return ExitCodes.Success;
        });
        return (environment, requirements, exitCode);
    }

    async Task<StackPreparation> PrepareExtensions(RunLaunch launch, StackPreparation stack, ExtensionPreparation extensions, CancellationToken cancellationToken)
    {
        var environment = extensions.Environment;
        var (plan, missing) = RunExtensions.Plan(extensions.Requirements, environment, extensions.Admitted, ModelFolder(launch.Target), launch.Target is DirectoryInfo);
        if (plan is null)
        {
            RunOutput.WriteMissingKeys(launch.Format, environment with { Missing = missing }, launch.Target.FullName);
            return new(null, null, ExitCodes.ValidationError);
        }

        try
        {
            var files = await _writeExtensions(plan, stack.Directory!.FullName, cancellationToken);
            return stack with { Extensions = new(plan, files) };
        }
        catch (InvalidOperationException exception)
        {
            OutputFormatter.WriteError(launch.Format, exception.Message, "Nothing was started - give the setting a single-line value, or a registry host without a port", ExitCodes.ValidationErrorCode);
            return new(null, null, ExitCodes.ValidationError);
        }
    }

    internal sealed record PreparedExtensions(StageExtensions Plan, StageExtensionFiles Files);

    internal sealed record RunLaunch(FileSystemInfo Target, RunSettings Settings, string Format)
    {
        public RunSourceLocation SourceLocation => new(Target, SampleDataFile is not null);
        public StagePackageMounts? Packages { get; init; }
        public StageEndpoints Endpoints { get; init; } = null!;
        public string Engine { get; } = Settings.Engine ?? "semantic";
        public string? SampleDataFile { get; init; }
        public RunStackPlan? Stack { get; init; }
        public string? RunDirectory { get; init; }
        public PreparedExtensions? Extensions { get; init; }
        public string? Name { get; init; }
    }

    sealed record StackPreparation(RunStackPlan? Stack, DirectoryInfo? Directory, int ExitCode)
    {
        public PreparedExtensions? Extensions { get; init; }
    }

    sealed record ExtensionPreparation(ModelRequirements Requirements, RunEnvironment Environment, RunExtensionAdmitted Admitted);
}
