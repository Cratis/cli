// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Affected;

/// <summary>
/// Attributes coverage to test units by running them serially, each unit or each namespace group in its own process under a coverage collector.
/// Coverage tools report per run, not per test, so isolation is what makes the attribution exact and repeatable.
/// </summary>
/// <param name="runner">The runner of the test project.</param>
/// <param name="git">The repository.</param>
/// <param name="collector">The coverage collector executable: dotnet-coverage by default, or coverlet.</param>
/// <param name="parallelism">How many coverage runs may run at once. coverlet rewrites the assemblies it measures, so it always runs one.</param>
public class CoverageAttributor(ITestRunner runner, IGitRepository git, string collector = "dotnet-coverage", int parallelism = 1)
{
    bool IsCoverlet => Path.GetFileNameWithoutExtension(collector).StartsWith("coverlet", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Groups the units of a project into coverage runs.
    /// </summary>
    /// <param name="units">The units.</param>
    /// <param name="granularity">What a unit is.</param>
    /// <param name="grouping">How units share a run.</param>
    /// <param name="maxGroups">The most runs, or 0 for no limit.</param>
    /// <returns>The units of each run.</returns>
    public static IReadOnlyList<IReadOnlyList<string>> GroupUnits(IReadOnlyList<string> units, UnitGranularity granularity, AttributionGroup grouping, int maxGroups)
    {
        if (grouping != AttributionGroup.Namespace)
        {
            return [.. units.Select(unit => (IReadOnlyList<string>)[unit])];
        }

        var byNamespace = units
            .GroupBy(unit => UnitNames.GroupOf(unit, granularity), StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => group.ToList())
            .ToList();
        return [.. BoundGroups(byNamespace, maxGroups)];
    }

    /// <summary>
    /// Splits every group whose filter would be longer than the limit into consecutive runs within it.
    /// The whole test command reaches the collector as one argument, and an operating system caps the length of a single argument.
    /// A unit that alone exceeds the limit still runs, on its own.
    /// </summary>
    /// <param name="groups">The units of each run.</param>
    /// <param name="filterLength">The filter length of one unit.</param>
    /// <param name="maxLength">The longest filter of one run, or 0 for no limit.</param>
    /// <returns>The units of each run, each run within the limit.</returns>
    public static IReadOnlyList<IReadOnlyList<string>> LimitFilterLength(IReadOnlyList<IReadOnlyList<string>> groups, Func<string, int> filterLength, int maxLength)
    {
        if (maxLength <= 0)
        {
            return groups;
        }

        var limited = new List<IReadOnlyList<string>>();
        foreach (var group in groups)
        {
            var current = new List<string>();
            var length = 0;
            foreach (var unit in group)
            {
                var unitLength = filterLength(unit);
                if (current.Count > 0 && length + unitLength > maxLength)
                {
                    limited.Add(current);
                    current = [];
                    length = 0;
                }

                current.Add(unit);
                length += unitLength;
            }

            if (current.Count > 0)
            {
                limited.Add(current);
            }
        }

        return limited;
    }

    /// <summary>
    /// Runs every unit of a test project and builds its coverage map.
    /// </summary>
    /// <param name="assembly">The built test assembly.</param>
    /// <param name="project">The test project.</param>
    /// <param name="commit">The commit under test, recorded in the map.</param>
    /// <param name="granularity">What a unit is.</param>
    /// <param name="grouping">How many units share one coverage run.</param>
    /// <param name="maxGroups">The most coverage runs for the project, or 0 for no limit.</param>
    /// <param name="workDirectory">A directory for the temporary coverage reports.</param>
    /// <param name="maxFilterLength">The longest filter text, in characters, of one coverage run, or 0 for no limit.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>The map and whether every unit passed.</returns>
    public async Task<(CoverageMap Map, bool AllPassed)> AttributeAsync(
        TestAssembly assembly,
        ProjectDefinition project,
        string commit,
        UnitGranularity granularity,
        AttributionGroup grouping,
        int maxGroups,
        string workDirectory,
        int maxFilterLength,
        CancellationToken cancellationToken)
    {
        var units = await runner.DiscoverUnitsAsync(assembly, granularity, cancellationToken);
        var tracked = git.ListFiles(commit).ToHashSet(StringComparer.Ordinal);
        var declarations = DeclarationFinder.FindInProject(git.Root, project, tracked);
        Directory.CreateDirectory(workDirectory);

        var groups = LimitFilterLength(
            GroupUnits(units, granularity, grouping, maxGroups),
            unit => FilterLength(runner.CreateUnitFilter(unit, granularity)),
            maxFilterLength);

        var degree = IsCoverlet ? 1 : Math.Max(1, parallelism);
        var watched = await CanWatchAsync(assembly, cancellationToken);
        var covered = new IReadOnlySet<string>[groups.Count];
        var passed = new bool[groups.Count];
        var hung = 0;
        var skipped = 0;

        await Parallel.ForEachAsync(
            Enumerable.Range(0, groups.Count),
            new ParallelOptions { MaxDegreeOfParallelism = degree, CancellationToken = cancellationToken },
            async (index, token) =>
            {
                if (Volatile.Read(ref hung) != 0)
                {
                    // The map is not written after a hang, and every further run could wait for the same time limit.
                    Interlocked.Increment(ref skipped);
                    covered[index] = new HashSet<string>(StringComparer.Ordinal);
                    return;
                }

                var report = Path.Combine(workDirectory, $"group-{index}.cobertura.xml");
                File.Delete(report);
                var filter = groups[index].SelectMany(unit => runner.CreateUnitFilter(unit, granularity)).ToList();
                var exit = 0;
                for (var attempt = 1; attempt <= 2; attempt++)
                {
                    // Output of concurrent runs would interleave, so it is kept and shown only for a run that failed.
                    var (result, stopped) = await RunGroupAsync(assembly, filter, report, watched, degree > 1, token);
                    exit = result.ExitCode;
                    if (exit != 0 && degree > 1)
                    {
                        await Console.Out.WriteLineAsync($"::group::{groups[index][0]} (and {groups[index].Count - 1} more) exited with {exit} on attempt {attempt}\n{result.Output}\n{result.Error}\n::endgroup::");
                    }

                    if (exit == 0)
                    {
                        break;
                    }

                    // A run that failed may have stopped early, so its coverage is partial; one retry absorbs a flake.
                    // A hang is not retried, because the retry could wait for the whole time limit again.
                    File.Delete(report);
                    if (stopped)
                    {
                        Volatile.Write(ref hung, 1);
                    }

                    if (Volatile.Read(ref hung) != 0)
                    {
                        break;
                    }
                }

                passed[index] = exit == 0;
                covered[index] = File.Exists(report)
                    ? CoberturaReader.Files(await File.ReadAllTextAsync(report, token), git.Root, tracked)
                    : new HashSet<string>(StringComparer.Ordinal);
                File.Delete(report);
            });

        if (hung != 0)
        {
            await Console.Error.WriteLineAsync($"{project.Path}: a spec class hung; the coverage map is not updated. Coverage runs not started: {skipped} of {groups.Count}.");
        }

        var collected = new List<(string, IEnumerable<string>, IEnumerable<string>)>();
        for (var index = 0; index < groups.Count; index++)
        {
            foreach (var unit in groups[index])
            {
                var className = granularity == UnitGranularity.Test ? UnitNames.ClassOf(unit) : unit;
                declarations.TryGetValue(className, out var declaredIn);
                collected.Add((unit, covered[index], declaredIn ?? []));
            }
        }

        var allPassed = passed.All(ok => ok);
        return (CoverageMap.Create(commit, project.Path, granularity, collected), allPassed);
    }

    static int FilterLength(IReadOnlyList<string> filter) => filter.Sum(argument => Quote(argument).Length + 1);

    static List<List<string>> BoundGroups(List<List<string>> groups, int maxGroups)
    {
        if (maxGroups <= 0 || groups.Count <= maxGroups)
        {
            return groups;
        }

        var total = groups.Sum(group => group.Count);
        var target = (double)total / maxGroups;
        var bounded = new List<List<string>>();
        var current = new List<string>();
        foreach (var group in groups)
        {
            current.AddRange(group);
            if (current.Count >= target && bounded.Count < maxGroups - 1)
            {
                bounded.Add(current);
                current = [];
            }
        }

        if (current.Count > 0)
        {
            bounded.Add(current);
        }

        return bounded;
    }

    static string Quote(string argument) =>
        argument.Length > 0 && argument.All(c => char.IsLetterOrDigit(c) || "/._-:+=".Contains(c, StringComparison.Ordinal))
            ? argument
            : "\"" + argument.Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    async Task<bool> CanWatchAsync(TestAssembly assembly, CancellationToken cancellationToken)
    {
        if (!await runner.CanWatchAsync(assembly, cancellationToken))
        {
            return false;
        }

        if (!IsCoverlet)
        {
            return true;
        }

        // coverlet restores the assemblies it rewrote when it exits, so stopping it would leave them instrumented.
        await Console.Error.WriteLineAsync($"{assembly.Project}: running without the spec hang watchdog; it cannot stop coverlet safely.");
        return false;
    }

    async Task<(ProcessResult Result, bool Hung)> RunGroupAsync(TestAssembly assembly, IReadOnlyList<string> filter, string report, bool watched, bool capture, CancellationToken cancellationToken)
    {
        if (watched)
        {
            await using var output = new StringWriter(CultureInfo.InvariantCulture);
            await using var error = new StringWriter(CultureInfo.InvariantCulture);
            var run = new WatchedRun(assembly, filter, command => [collector, .. CollectorArguments(assembly, command, report)], git.Root);
            var (exitCode, hung) = await runner.RunWatchedAsync(run, capture ? output : Console.Out, capture ? error : Console.Error, cancellationToken);
            return (new ProcessResult(exitCode, output.ToString(), error.ToString()), hung);
        }

        var arguments = CollectorArguments(assembly, runner.GetCommand(assembly, filter), report);
        return capture
            ? (await Task.Run(() => ProcessRunner.Run(collector, arguments, git.Root), cancellationToken), false)
            : (new ProcessResult(await ProcessRunner.RunInheritedAsync(collector, arguments, git.Root, cancellationToken), string.Empty, string.Empty), false);
    }

    IReadOnlyList<string> CollectorArguments(TestAssembly assembly, IReadOnlyList<string> command, string report)
    {
        // coverlet instruments the assemblies next to the test assembly and then runs the target; dotnet-coverage attaches a profiler to the command.
        if (IsCoverlet)
        {
            return [assembly.AssemblyPath, "--target", command[0], "--targetargs", string.Join(' ', command.Skip(1).Select(Quote)), "--format", "cobertura", "--output", report];
        }

        return ["collect", "--output", report, "--output-format", "cobertura", "--nologo", string.Join(' ', command.Select(Quote))];
    }
}
