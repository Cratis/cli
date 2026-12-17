// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli;
using Cratis.Cli.Commands.Ai;
using Cratis.Cli.Commands.Build;
using Cratis.Cli.Commands.New;
using Cratis.Cli.Commands.Run;
using Cratis.Cli.Commands.Screenplay;
using Cratis.Cli.Commands.Version;

args = DesktopMcpRoute.Normalize(args);
var invocation = new CliInvocation(args);

// Verification owns its entire output and must validate before any Docker inspection.
return invocation.IsRunVerification() ? await RunCommand(invocation) : await RunInteractiveCli(invocation);

static async Task<int> RunInteractiveCli(CliInvocation invocation)
{
    var protocol = invocation.IsProtocol;
    var currentVersion = VersionCommand.GetCliVersion();

    // The request carries its own five second timeout. A deadline measured from here would instead be spent while
    // the command runs, so anything slower than that - the workbench, a run, generating a screenplay - would cancel
    // the check before it ever finished, leaving both the hint and the cached answer permanently out of reach.
    var completing = invocation.IsCompletion;

    // The refreshes these checks leave running behind a cached answer are waited for below, and only these. Begin
    // also makes the set reachable for the command that runs below, which can start a check of its own.
    var refreshes = VersionRefreshes.Begin();

    // Local analyzers promise no network.
    var offline = invocation.IsLocalAnalysis;
    var updateCheckTask = protocol || completing || offline ? Task.FromResult<string?>(null) : UpdateChecker.CheckForUpdate(currentVersion, refreshes);

    // Only reports anything when a Stage image is already on this computer - most commands never touch Docker
    // at all, and a check that mentioned a multi-hundred-megabyte image nobody asked for would be noise, not a hint.
    var stageImageCheckTask = protocol || offline ? Task.FromResult<string?>(null) : StageImageUpdate.CheckForUpdate(false, refreshes);

    // The same for the packaged builder images: only the ones already on this computer are ever looked up.
    var builderImageCheckTask = protocol || completing || offline
        ? Task.FromResult<IReadOnlyList<BuilderImageVersion>>([])
        : BuilderImageUpdate.CheckForUpdate(false, refreshes);

    // Only reports anything when this directory has the Cratis AI corpus installed, and never touches the network
    // when the hint could not be shown anyway.
    var showsAiHint = invocation.StartsAiUpdateCheck();
    var aiUpdateCheckTask = showsAiHint
        ? AiUpdateCheck.CheckForUpdate(Directory.GetCurrentDirectory(), refreshes)
        : Task.FromResult<AiCorpusUpdate?>(null);

    ShowInteractiveContext(invocation);
    var exitCode = await RunCommand(invocation);
    ShowCommunityPointer(invocation, exitCode);

    if (invocation.ShowsUpdateHints())
    {
        // Most commands finish faster than the checks, so give them one short, shared grace window to catch up
        // rather than only showing a hint when its check happens to have finished already. The same window lets
        // a refresh started behind a cached answer record its result - including one a check starts only after
        // the command has finished; anything still running after it is cut off.
        await CachedVersionCheck.WhenSettled([updateCheckTask, stageImageCheckTask, builderImageCheckTask, aiUpdateCheckTask], Task.Delay(300), refreshes);

        var strategy = CliUpdate.DetectStrategy();
        ShowHint(updateCheckTask, latestVersion => CliUpdate.GetUpdateHint(strategy, currentVersion, latestVersion));
        ShowHint(stageImageCheckTask, latestStageVersion => $"Stage image update available: {latestStageVersion} - run 'cratis update'");
        ShowHints(builderImageCheckTask, BuilderImageUpdate.HintFor);
        ShowHint(aiUpdateCheckTask, AiUpdateCheck.GetUpdateHint);
    }

    return exitCode;
}

static void ShowInteractiveContext(CliInvocation invocation)
{
    if (!invocation.ShowsInteractiveContext())
    {
        return;
    }

    Banner.Render();
    FirstRunDetector.ShowIfNeeded();

    // Show static context status so the user immediately sees where the CLI is pointed.
    // This reads from config only — no connection attempt, instant output.
    var config = CliConfiguration.Load();
    var ctx = config.GetCurrentContext();
    var server = ctx.Server ?? "chronicle://localhost:35000";
    var muted = OutputFormatter.Muted.ToMarkup();
    var accent = OutputFormatter.Accent.ToMarkup();
    AnsiConsole.MarkupLine($"  [{muted}]Context:[/] [{accent}]{config.ActiveContextName.EscapeMarkup()}[/] [{muted}]→[/] {server.EscapeMarkup()}");
    AnsiConsole.WriteLine();
}

static async Task<int> RunCommand(CliInvocation invocation)
{
    var args = invocation.Arguments;

    // The CLI framework silently discards options it does not recognize, which would swallow
    // template parameters (--Framework, --Database, ...) before the binder sees them. For the new
    // command, capture them first and hand them to the template parameter binder instead.
    var forwardedArgs = args.Length > 0 && args[0] == "new"
        ? NewCommandArguments.Partition(args)
        : args;
    var console = invocation.IsProtocol
        ? AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(Console.Error) })
        : null;
    return await CliApp.Create(console, args, invocation.UsesCompactHelp()).RunAsync(forwardedArgs);
}

static void ShowCommunityPointer(CliInvocation invocation, int exitCode)
{
    if (exitCode != ExitCodes.Success)
    {
        return;
    }
    if (invocation.ShowsCommunityPointer())
    {
        AnsiConsole.MarkupLine($"  [{OutputFormatter.Muted.ToMarkup()}]Questions? Ask on Discord: https://discord.gg/kt4AMpV8WV[/]");
    }
}

// A check that has not finished, or failed, shows nothing: a missing hint never fails the command it follows.
static void ShowHints<T>(Task<IReadOnlyList<T>> check, Func<T, string> hint)
    where T : class
{
    if (!check.IsCompletedSuccessfully)
    {
        return;
    }

    foreach (var result in check.Result)
    {
        ShowHint(Task.FromResult<T?>(result), hint);
    }
}

static void ShowHint<T>(Task<T?> check, Func<T, string> hint)
    where T : class
{
    if (check.IsCompletedSuccessfully && check.Result is { } result)
    {
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine($"  [{OutputFormatter.Warning.ToMarkup()}]\u2191 {hint(result).EscapeMarkup()}[/]");
    }
}

