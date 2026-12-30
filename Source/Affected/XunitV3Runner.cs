// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.RegularExpressions;

namespace Cratis.Affected;

/// <summary>
/// Runs xUnit v3 test projects, which are executables: dotnet &lt;assembly&gt;.dll -filter &lt;query&gt;.
/// </summary>
/// <param name="repositoryRoot">The working tree root.</param>
/// <param name="configuration">The build configuration to build and run.</param>
/// <param name="framework">The target framework to build, or null for a project with a single one.</param>
/// <param name="buildArguments">Extra arguments for every dotnet build.</param>
/// <param name="companionsOf">The projects to build before a test project because it uses their output without referencing them.</param>
public partial class XunitV3Runner(string repositoryRoot, string configuration = "Release", string? framework = null, IReadOnlyList<string>? buildArguments = null, Func<string, IReadOnlyList<string>>? companionsOf = null) : ITestRunner
{
    /// <summary>
    /// Gets the inactivity limits for this runner, or null to use the runner's original output without a watchdog.
    /// </summary>
    public SpecHangLimits? HangLimits { get; init; }

    /// <summary>
    /// Gets a value indicating whether the test projects are already built: nothing is compiled or restored, and a project
    /// without its output fails instead of being built.
    /// </summary>
    /// <remarks>
    /// For a run that an earlier step built, typically on another machine: the output folders are all it needs, so the
    /// machine that runs the tests needs no package cache and no memory for a compiler.
    /// </remarks>
    public bool Prebuilt { get; init; }

    [GeneratedRegex(@"^[\p{L}_][\w.+`<>,]*$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TypeNamePattern { get; }

    [GeneratedRegex(@"Test method:\s+(?<name>\S+)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TestMethodPattern { get; }

    /// <inheritdoc/>
    public async Task<TestAssembly> BuildAsync(string project, CancellationToken cancellationToken)
    {
        if (Prebuilt)
        {
            return await LocateAsync(project, cancellationToken);
        }

        foreach (var companion in companionsOf?.Invoke(project) ?? [])
        {
            var companionBuild = await BuildWithAsync(companion, framework, cancellationToken);
            if (companionBuild.Built.ExitCode != 0)
            {
                throw new AffectedException($"Building {companion}, which {project} needs, failed:\n{companionBuild.Built.Output}\n{companionBuild.Built.Error}");
            }
        }

        var withFramework = await BuildWithAsync(project, framework, cancellationToken);
        if (withFramework.Built.ExitCode != 0
            && framework is not null
            && withFramework.Built.Output.Contains("NETSDK1005", StringComparison.Ordinal))
        {
            // The project does not target the requested framework. A project with one framework is built for it.
            var own = await BuildWithAsync(project, await SingleFrameworkOfAsync(project, cancellationToken), cancellationToken);
            if (own.Built.ExitCode == 0)
            {
                withFramework = own;
            }
        }

        var (built, evaluated) = withFramework;
        if (built.ExitCode != 0)
        {
            throw new AffectedException($"Building {project} failed:\n{built.Output}\n{built.Error}");
        }

        if (evaluated.ExitCode != 0)
        {
            throw new AffectedException($"Reading the output path of {project} failed:\n{evaluated.Output}\n{evaluated.Error}");
        }

        return new TestAssembly(project, ParseTargetPath(evaluated.Output));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> DiscoverUnitsAsync(TestAssembly assembly, UnitGranularity granularity, CancellationToken cancellationToken)
    {
        return await List(assembly, granularity, [], cancellationToken);
    }

    /// <inheritdoc/>
    public IReadOnlyList<IReadOnlyList<string>> CreateFilterBatches(IReadOnlyList<SelectionEntry> entries, UnitGranularity granularity, int maxLength) =>
        XunitV3Filter.CreateBatches(entries, granularity, maxLength);

    /// <inheritdoc/>
    public IReadOnlyList<string> CreateUnitFilter(string unit, UnitGranularity granularity) =>
        [.. XunitV3Filter.QueriesForUnit(unit, granularity).SelectMany(query => new[] { "-filter", query })];

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> ListMatchedAsync(TestAssembly assembly, IReadOnlyList<string> arguments, UnitGranularity granularity, CancellationToken cancellationToken) =>
        List(assembly, granularity, arguments, cancellationToken);

    /// <inheritdoc/>
    public Task<int> RunAsync(TestAssembly assembly, IReadOnlyList<string> arguments, string? resultsFile, CancellationToken cancellationToken)
    {
        var command = GetCommand(assembly, arguments).ToList();
        if (resultsFile is not null)
        {
            // The runner starts in the assembly's folder, so the result path must not depend on the working directory.
            var fullPath = Path.GetFullPath(resultsFile);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            command.AddRange(["-result-trx", fullPath]);
        }

        return HangLimits is { } limits
            ? Execution(limits, Console.Out, Console.Error).RunAsync(assembly, command, cancellationToken)
            : ProcessRunner.RunInheritedAsync(command[0], command.Skip(1), Path.GetDirectoryName(assembly.AssemblyPath)!, cancellationToken);
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> GetCommand(TestAssembly assembly, IReadOnlyList<string> arguments) => ["dotnet", assembly.AssemblyPath, .. arguments];

    /// <inheritdoc/>
    public Task<bool> CanWatchAsync(TestAssembly assembly, CancellationToken cancellationToken) =>
        HangLimits is { } limits
            ? Execution(limits, Console.Out, Console.Error).CanWatchAsync(assembly, GetCommand(assembly, [])[0], cancellationToken)
            : Task.FromResult(false);

    /// <inheritdoc/>
    public async Task<WatchedRunResult> RunWatchedAsync(WatchedRun run, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        var limits = HangLimits ?? throw new AffectedException("A watched run needs inactivity limits.");
        var command = run.Wrap(XunitV3Execution.WithJsonReporter(GetCommand(run.Assembly, run.Arguments)));
        var exitCode = await Execution(limits, output, error).RunWatchedAsync(run.Assembly, command, run.WorkingDirectory, cancellationToken);
        return new WatchedRunResult(exitCode, exitCode == XunitV3Execution.HangExitCode);
    }

    static XunitV3Execution Execution(SpecHangLimits limits, TextWriter output, TextWriter error) => new(limits, TimeProvider.System, output, error);

    static string ParseTargetPath(string output)
    {
        var text = output.Trim();
        if (text.StartsWith('{'))
        {
            using var document = JsonDocument.Parse(text);
            var path = document.RootElement.GetProperty("Properties").GetProperty("TargetPath").GetString();
            return string.IsNullOrWhiteSpace(path)
                ? throw new AffectedException("The build reported no target path. A project that targets several frameworks needs one of them chosen with --framework.")
                : path;
        }

        return text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault()
            ?? throw new AffectedException("The build reported no target path.");
    }

    async Task<IReadOnlyList<string>> List(TestAssembly assembly, UnitGranularity granularity, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var kind = granularity == UnitGranularity.Test ? "full" : "classes";
        var command = GetCommand(assembly, ["-list", kind, "-noColor", .. arguments]);
        var result = await Task.Run(() => ProcessRunner.Run(command[0], command.Skip(1), Path.GetDirectoryName(assembly.AssemblyPath)!), cancellationToken);
        if (result.ExitCode != 0)
        {
            throw new AffectedException($"Listing the tests of {assembly.Project} failed:\n{result.Output}\n{result.Error}");
        }

        var lines = result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var units = granularity == UnitGranularity.Test
            ? lines.Select(line => TestMethodPattern.Match(line)).Where(match => match.Success).Select(match => match.Groups["name"].Value)
            : lines.Where(line => TypeNamePattern.IsMatch(line) && !line.StartsWith("xUnit", StringComparison.Ordinal));
        return [.. units.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    async Task<TestAssembly> LocateAsync(string project, CancellationToken cancellationToken)
    {
        var (path, evaluated) = await TargetPathOfAsync(project, framework, cancellationToken);
        if (framework is not null && (path is null || !File.Exists(path)))
        {
            // The project does not target the requested framework. A project with one framework was built for it.
            var own = await SingleFrameworkOfAsync(project, cancellationToken);
            if (own is not null && own != framework)
            {
                var (ownPath, ownEvaluated) = await TargetPathOfAsync(project, own, cancellationToken);
                (path, evaluated) = (ownPath ?? path, ownPath is null ? evaluated : ownEvaluated);
            }
        }

        if (path is null)
        {
            throw new AffectedException(evaluated.ExitCode == 0
                ? $"{project} reported no target path. A project that targets several frameworks needs one of them chosen with --framework."
                : $"Reading the output path of {project} failed:\n{evaluated.Output}\n{evaluated.Error}");
        }

        return File.Exists(path)
            ? new TestAssembly(project, path)
            : throw new AffectedException($"{project} is not built: {path} does not exist. --no-build runs what an earlier step built with the same configuration, framework and build arguments.");
    }

    async Task<(string? Path, ProcessResult Evaluated)> TargetPathOfAsync(string project, string? targetFramework, CancellationToken cancellationToken)
    {
        // Evaluation only: no restore and no target runs, so it needs neither the packages nor the intermediate files.
        var arguments = new List<string> { "msbuild", project, $"-p:Configuration={configuration}", "-nologo" };
        if (targetFramework is not null)
        {
            arguments.Add($"-p:TargetFramework={targetFramework}");
        }

        arguments.AddRange(buildArguments ?? []);
        arguments.Add("-getProperty:TargetPath");
        var result = await Task.Run(() => ProcessRunner.Run("dotnet", arguments, repositoryRoot), cancellationToken);
        var path = result.ExitCode == 0 ? result.Output.Trim() : string.Empty;
        return (path.Length == 0 ? null : ParseTargetPath(path), result);
    }

    async Task<string?> SingleFrameworkOfAsync(string project, CancellationToken cancellationToken)
    {
        var arguments = new List<string> { "msbuild", project, $"-p:Configuration={configuration}", "-nologo", "-getProperty:TargetFrameworks,TargetFramework" };
        arguments.AddRange(buildArguments ?? []);
        var result = await Task.Run(() => ProcessRunner.Run("dotnet", arguments, repositoryRoot), cancellationToken);
        if (result.ExitCode != 0 || !result.Output.TrimStart().StartsWith('{'))
        {
            return null;
        }

        using var document = JsonDocument.Parse(result.Output.Trim());
        var properties = document.RootElement.GetProperty("Properties");
        var frameworks = (properties.GetProperty("TargetFrameworks").GetString() ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (frameworks.Length == 1)
        {
            return frameworks[0];
        }

        var single = properties.GetProperty("TargetFramework").GetString();
        return string.IsNullOrWhiteSpace(single) ? null : single;
    }

    async Task<(ProcessResult Built, ProcessResult Evaluated)> BuildWithAsync(string project, string? targetFramework, CancellationToken cancellationToken)
    {
        var arguments = new List<string> { "build", project, "-c", configuration, "-nologo", "-v", "q" };
        if (targetFramework is not null)
        {
            arguments.AddRange(["-f", targetFramework]);
        }

        arguments.AddRange(buildArguments ?? []);

        var built = await Task.Run(() => ProcessRunner.Run("dotnet", arguments, repositoryRoot), cancellationToken);
        if (built.ExitCode != 0)
        {
            return (built, built);
        }

        // -getProperty only evaluates the project and builds nothing, so it must follow the build.
        var evaluated = await Task.Run(() => ProcessRunner.Run("dotnet", [.. arguments, "-getProperty:TargetPath"], repositoryRoot), cancellationToken);
        return (built, evaluated);
    }
}
