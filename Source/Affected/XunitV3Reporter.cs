// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;

namespace Cratis.Affected;

internal sealed class XunitV3Reporter(string assembly, SpecHangWatchdog watchdog, Action<string> output, Action<string> error)
{
    static readonly FrozenDictionary<string, string> _assemblyStages = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["discovery-starting"] = "Discovering:",
        ["discovery-complete"] = "Discovered: ",
        ["test-assembly-starting"] = "Starting:   "
    }.ToFrozenDictionary(StringComparer.Ordinal);

    static readonly FrozenSet<string> _unrenderedProgress = new[]
    {
        "test-case-discovered", "test-case-starting", "test-case-finished",
        "test-collection-starting", "test-collection-finished", "test-method-starting", "test-method-finished", "test-output",
        "before-test-starting", "before-test-finished", "after-test-starting", "after-test-finished",
        "test-class-construction-finished", "test-class-dispose-starting", "test-class-dispose-finished"
    }.ToFrozenSet(StringComparer.Ordinal);

    readonly string _name = Path.GetFileNameWithoutExtension(assembly);

    internal void Consume(string line)
    {
        if (XunitV3ProgressMessage.Parse(line, out var jsonStart) is not { } message)
        {
            output(line);
            return;
        }

        if (XunitV3ProgressMessage.WithoutTrailingColor(line[..jsonStart]) is { Length: > 0 } prefix)
        {
            output(prefix);
        }

        if (!ConsumeProgress(message))
        {
            output(line[jsonStart..]);
        }
    }

    static string FailureDetails(XunitV3ProgressMessage message, string heading)
    {
        IEnumerable<string?>?[] sections = [[heading], message.ExceptionTypes, message.Messages, message.StackTraces, message.Warnings, [message.Output]];
        return string.Join('\n', sections.OfType<IEnumerable<string?>>().SelectMany(lines => lines));
    }

    bool ConsumeProgress(XunitV3ProgressMessage message) =>
        _unrenderedProgress.Contains(message.Type ?? string.Empty) || Track(message) || Render(message);

    bool Track(XunitV3ProgressMessage message)
    {
        switch (message)
        {
            case { Type: "test-class-starting", TestClassUniqueID: { } id, TestClassName: { } name }:
                watchdog.ClassStarted(id, name);
                return true;
            case { Type: "test-class-finished", TestClassUniqueID: { } id }:
                watchdog.ClassFinished(id);
                return true;
            case { Type: "test-starting", TestUniqueID: { } id, TestDisplayName: { } name }:
                watchdog.TestStarted(message.TestClassUniqueID, id, name);
                return true;
            case { Type: "test-class-construction-starting", TestUniqueID: { } id }:
                // xUnit reports test-starting before the test gets a scheduler slot, and this message after.
                watchdog.TestRunning(message.TestClassUniqueID, id);
                return true;
            case { Type: "test-finished", TestUniqueID: { } id }:
                watchdog.TestFinished(message.TestClassUniqueID, id);
                return true;
            default:
                return false;
        }
    }

    bool Render(XunitV3ProgressMessage message)
    {
        if (RenderAssemblyStage(message))
        {
            return true;
        }

        switch (message.Type)
        {
            case "test-assembly-finished":
                output(AssemblySummary(message));
                return true;
            case "diagnostic" or "internal-diagnostic":
                output(message.Message ?? string.Empty);
                return true;
            default:
                return RenderTestResult(message);
        }
    }

    bool RenderAssemblyStage(XunitV3ProgressMessage message)
    {
        if (!_assemblyStages.TryGetValue(message.Type ?? string.Empty, out var stage))
        {
            return false;
        }

        output($"  {stage} {_name}");
        return true;
    }

    bool RenderTestResult(XunitV3ProgressMessage message)
    {
        var name = DisplayName(message);
        switch (message.Type)
        {
            case "test-skipped":
                output($"    {name} [SKIP]\n      {message.Reason}");
                WriteCapturedOutput(message);
                WriteWarnings(name, message.Warnings);
                return true;
            case "test-failed" or "error" or "fatal-error":
            case { } type when type.EndsWith("-cleanup-failure", StringComparison.Ordinal):
                error(FailureDetails(message, $"    {name ?? message.Type} [FAIL]"));
                return true;
            case "test-passed" when message.Warnings is { Length: > 0 }:
                WriteCapturedOutput(message);
                WriteWarnings(name, message.Warnings);
                return true;
            case "test-passed" or "test-not-run":
                return true;
            default:
                return false;
        }
    }

    void WriteCapturedOutput(XunitV3ProgressMessage message)
    {
        if (message.Output is { Length: > 0 } text)
        {
            output(text);
        }
    }

    void WriteWarnings(string? name, IEnumerable<string>? warnings)
    {
        foreach (var warning in warnings ?? [])
        {
            output($"    {name} [WARN] {warning}");
        }
    }

    string AssemblySummary(XunitV3ProgressMessage message) =>
        $"  Finished:    {_name} (total: {message.TestsTotal}, failed: {message.TestsFailed}, " +
        $"skipped: {message.TestsSkipped}, not run: {message.TestsNotRun}, time: {message.ExecutionTime}s)";

    string? DisplayName(XunitV3ProgressMessage message) =>
        (message.TestUniqueID is { } id ? watchdog.TestName(id) : null) ?? message.TestDisplayName;
}
