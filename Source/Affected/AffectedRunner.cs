// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Affected;

/// <summary>
/// Carries out a plan: runs each test project as decided.
/// </summary>
/// <param name="runner">The test runner strategy.</param>
/// <param name="shard">The part of the plan this run carries out, or null for all of it.</param>
/// <param name="maxFilterLength">The longest filter one test process is given when a shard selects classes.</param>
public class AffectedRunner(ITestRunner runner, Shard? shard = null, int maxFilterLength = 100_000)
{
    /// <summary>
    /// Runs the planned tests.
    /// </summary>
    /// <param name="report">The plan.</param>
    /// <param name="resultsDirectory">Where TRX result files are written.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>Zero when every run passed, otherwise the first failing exit code. A project that does not build, or whose classes cannot be listed for a shard, fails the run but never stops the others.</returns>
    public async Task<int> RunAsync(SelectionReport report, string resultsDirectory, CancellationToken cancellationToken = default)
    {
        var exitCode = 0;
        foreach (var plan in report.Projects.Where(plan => plan.Selection.Mode != SelectionMode.Skip))
        {
            TestAssembly assembly;
            try
            {
                assembly = plan.Assembly ?? await runner.BuildAsync(plan.Selection.Project, cancellationToken);
            }
            catch (AffectedException exception)
            {
                // One project that does not build must not hide the results of every project after it.
                await Console.Error.WriteLineAsync($"::error title=affected-tests::{plan.Selection.Project} could not be built or located: {exception.Message}");
                exitCode = exitCode == 0 ? 1 : exitCode;
                continue;
            }

            var name = plan.Selection.Project.Replace('/', '_');
            var batches = BatchesOf(plan);
            if (shard is { Splits: true })
            {
                try
                {
                    batches = await BatchesOfShardAsync(shard, plan, assembly, batches, cancellationToken);
                }
                catch (AffectedException exception)
                {
                    // A shard that cannot list what it runs must fail: its classes run nowhere else.
                    await Console.Error.WriteLineAsync($"::error title=affected-tests::the classes of {plan.Selection.Project} could not be listed for shard {shard}: {exception.Message}");
                    exitCode = exitCode == 0 ? 1 : exitCode;
                    continue;
                }

                if (batches.Count == 0)
                {
                    await Console.Out.WriteLineAsync($"{plan.Selection.Project}: nothing to run in shard {shard}");
                    continue;
                }
            }

            for (var index = 0; index < batches.Count; index++)
            {
                var results = Path.Combine(resultsDirectory, $"{name}.{index}.trx");
                var code = await runner.RunAsync(assembly, batches[index], results, cancellationToken);
                if (code != 0 && exitCode == 0)
                {
                    exitCode = code;
                }
            }
        }

        return exitCode;
    }

    static IReadOnlyList<IReadOnlyList<string>> BatchesOf(ProjectPlan plan)
    {
        if (plan.Selection.Mode == SelectionMode.All)
        {
            return [[]];
        }

        return plan.FilterBatches;
    }

    async Task<IReadOnlyList<IReadOnlyList<string>>> BatchesOfShardAsync(
        Shard shard,
        ProjectPlan plan,
        TestAssembly assembly,
        IReadOnlyList<IReadOnlyList<string>> batches,
        CancellationToken cancellationToken)
    {
        // A project whose tests are already selected by filters is small: it runs whole, in the one shard that owns it.
        if (plan.Selection.Mode != SelectionMode.All)
        {
            return shard.Owns(plan.Selection.Project) ? batches : [];
        }

        var classes = await runner.DiscoverUnitsAsync(assembly, UnitGranularity.Class, cancellationToken);
        var owned = classes.Where(shard.Owns).ToList();
        if (owned.Count == 0)
        {
            return [];
        }

        var filters = runner.CreateFilterBatches([.. owned.Select(name => new SelectionEntry(name, false))], UnitGranularity.Class, maxFilterLength);
        var matched = new HashSet<string>(StringComparer.Ordinal);
        foreach (var filter in filters)
        {
            matched.UnionWith(await runner.ListMatchedAsync(assembly, filter, UnitGranularity.Class, cancellationToken));
        }

        if (SelectionVerifier.Compare(owned.ToHashSet(StringComparer.Ordinal), matched) is not { } mismatch)
        {
            return filters;
        }

        // Every shard sees the same build and so the same mismatch: the project runs whole in the one shard that owns it,
        // instead of in parts that might leave a class out.
        var runsHere = shard.Owns(plan.Selection.Project);
        await Console.Out.WriteLineAsync($"::warning title=affected-tests::{plan.Selection.Project} is not split: {mismatch}. It runs whole in {(runsHere ? "this shard" : "another shard")}.");
        return runsHere ? [[]] : [];
    }
}
