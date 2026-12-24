// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Affected;

internal sealed class SpecHangWatchdog(string project, SpecHangLimits limits, TimeProvider clock)
{
    readonly Lock _gate = new();
    readonly Dictionary<string, OpenClass> _classes = [with(StringComparer.Ordinal)];
    readonly Dictionary<string, OpenTest> _tests = [with(StringComparer.Ordinal)];
    long _lastAssemblyProgress;

    internal void ClassStarted(string id, string name)
    {
        lock (_gate)
        {
            _lastAssemblyProgress = clock.GetTimestamp();
            _classes[id] = new(name, _lastAssemblyProgress);
        }
    }

    internal void ClassFinished(string id)
    {
        lock (_gate)
        {
            _lastAssemblyProgress = clock.GetTimestamp();
            _classes.Remove(id);
            foreach (var test in _tests.Where(test => test.Value.ClassId == id).Select(test => test.Key).ToArray())
            {
                _tests.Remove(test);
            }
        }
    }

    internal void TestStarted(string? classId, string id, string name)
    {
        lock (_gate)
        {
            RecordProgress(classId);
            _tests[id] = new(classId, name);
        }
    }

    internal void TestRunning(string? classId, string id)
    {
        lock (_gate)
        {
            RecordProgress(classId);
            if (_tests.TryGetValue(id, out var test))
            {
                _tests[id] = test with { Running = true };
            }
        }
    }

    internal void TestFinished(string? classId, string id)
    {
        lock (_gate)
        {
            RecordProgress(classId);
            _tests.Remove(id);
        }
    }

    internal string? TestName(string id)
    {
        lock (_gate)
        {
            return _tests.GetValueOrDefault(id)?.Name;
        }
    }

    internal (IReadOnlyList<string> Warnings, string? Failure) Check()
    {
        lock (_gate)
        {
            var now = clock.GetTimestamp();
            var assemblyIdle = clock.GetElapsedTime(_lastAssemblyProgress, now) >= limits.Failure;
            var classesWithRunningTests = _tests.Values.Where(test => test.Running).Select(test => test.ClassId).ToHashSet(StringComparer.Ordinal);
            var warnings = new List<string>();
            var timedOut = false;
            foreach (var (id, active) in _classes)
            {
                var elapsed = clock.GetElapsedTime(active.LastProgress, now);
                if (!active.Warned && elapsed >= limits.Warning)
                {
                    warnings.Add($"Warning: {project}: no progress in {active.Name} for {elapsed.TotalSeconds:F0} seconds.");
                    _classes[id] = active with { Warned = true };
                }

                // In parallel mode a class and its tests can open while they wait for a scheduler slot.
                timedOut |= elapsed >= limits.Failure && (assemblyIdle || classesWithRunningTests.Contains(id));
            }

            return (warnings, timedOut ? DescribeHang() : null);
        }
    }

    static string Names(IEnumerable<string> names) => string.Join(", ", names.Order(StringComparer.Ordinal).DefaultIfEmpty("(none)"));

    string DescribeHang() =>
        $"Error: {project}: spec class stopped making progress; test run timed out.\n" +
        $"Open spec classes: {Names(_classes.Values.Select(active => active.Name))}\n" +
        $"Open tests: {Names(_tests.Values.Select(active => active.Name))}";

    void RecordProgress(string? classId)
    {
        _lastAssemblyProgress = clock.GetTimestamp();
        if (classId is not null && _classes.TryGetValue(classId, out var active))
        {
            _classes[classId] = active with { LastProgress = _lastAssemblyProgress };
        }
    }

    sealed record OpenClass(string Name, long LastProgress, bool Warned = false);

    sealed record OpenTest(string? ClassId, string Name, bool Running = false);
}
