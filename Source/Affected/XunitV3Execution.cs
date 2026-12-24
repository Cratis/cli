// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Threading.Channels;

namespace Cratis.Affected;

internal sealed class XunitV3Execution(SpecHangLimits limits, TimeProvider clock, TextWriter output, TextWriter error)
{
    internal const int HangExitCode = 125;

    static readonly string[] _jsonReporter = ["-reporter", "json"];

    internal static IReadOnlyList<string> WithJsonReporter(IReadOnlyList<string> command) => [.. command, .. _jsonReporter];

    internal async Task<int> RunAsync(TestAssembly assembly, IReadOnlyList<string> command, CancellationToken cancellationToken)
    {
        var workingDirectory = Path.GetDirectoryName(assembly.AssemblyPath)!;
        return await CanWatchAsync(assembly, command[0], cancellationToken)
            ? await RunWatchedAsync(assembly, WithJsonReporter(command), workingDirectory, cancellationToken)
            : await ProcessRunner.RunInheritedAsync(command[0], command.Skip(1), workingDirectory, cancellationToken);
    }

    internal async Task<bool> CanWatchAsync(TestAssembly assembly, string executable, CancellationToken cancellationToken)
    {
        if (await OffersJsonReporterAsync(executable, assembly.AssemblyPath, Path.GetDirectoryName(assembly.AssemblyPath)!, cancellationToken))
        {
            return true;
        }

        await WriteFallbackNoticeAsync(assembly.Project, cancellationToken);
        return false;
    }

    internal async Task<int> RunWatchedAsync(TestAssembly assembly, IReadOnlyList<string> command, string workingDirectory, CancellationToken cancellationToken)
    {
        var watchdog = new SpecHangWatchdog(assembly.Project, limits, clock);
        using var running = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var checking = new CancellationTokenSource();
        using var forwarding = new CancellationTokenSource();
        var stdout = new ForwardedOutput(output, clock, forwarding.Token);
        var stderr = new ForwardedOutput(error, clock, forwarding.Token);
        var reporter = new XunitV3Reporter(assembly.AssemblyPath, watchdog, stdout.Write, stderr.Write);
#pragma warning disable CA2025 // The monitor is canceled and awaited in finally before its token source is disposed.
        var monitor = MonitorAsync(watchdog, stderr.Write, running, checking.Token);
#pragma warning restore CA2025
        try
        {
            return await ProcessRunner.RunRedirectedAsync(
                command, workingDirectory, (reporter.Consume, stderr.Write), running.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && running.IsCancellationRequested)
        {
            if (await monitor is { } failure)
            {
                stderr.Write(failure);
            }

            return HangExitCode;
        }
        finally
        {
            await checking.CancelAsync();
            await monitor;
            try
            {
                await Task.WhenAll(stdout.FinishAsync(cancellationToken), stderr.FinishAsync(cancellationToken));
            }
            finally
            {
                await forwarding.CancelAsync();
            }
        }
    }

    static async Task<bool> OffersJsonReporterAsync(string executable, string assembly, string workingDirectory, CancellationToken cancellationToken)
    {
        var help = new List<string>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var probe = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            // xUnit advertises the assembly's registered reporters without discovering or running any tests.
            await ProcessRunner.RunRedirectedAsync([executable, assembly, "-?"], workingDirectory, (help.Add, _ => { }), probe.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        return XunitV3ReporterSupport.OffersJsonReporter(help);
    }

    async Task WriteFallbackNoticeAsync(string project, CancellationToken cancellationToken)
    {
        var notice = $"{project}: running without the spec hang watchdog; the xUnit JSON reporter is unavailable or a custom reporter is in use.";
        try
        {
            await Task.Run(() => error.WriteLineAsync(notice), cancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(5), clock, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or TimeoutException)
        {
            // The notice must not prevent a fallback run if the caller is not reading the output.
        }
    }

    async Task<string?> MonitorAsync(SpecHangWatchdog watchdog, Action<string> writeError, CancellationTokenSource running, CancellationToken checking)
    {
        var pollInterval = TimeSpan.FromTicks(Math.Clamp(limits.Warning.Ticks / 10, TimeSpan.TicksPerMillisecond, TimeSpan.TicksPerSecond));
        using var timer = new PeriodicTimer(pollInterval, clock);
        try
        {
            while (await timer.WaitForNextTickAsync(checking))
            {
                var (warnings, failure) = watchdog.Check();
                foreach (var warning in warnings)
                {
                    writeError(warning);
                }

                if (failure is not null)
                {
                    await running.CancelAsync();
                    return failure;
                }
            }
        }
        catch (OperationCanceledException) when (checking.IsCancellationRequested)
        {
        }

        return null;
    }

    sealed class ForwardedOutput
    {
        readonly Channel<string> _messages = Channel.CreateUnbounded<string>();
        readonly TimeProvider _clock;
        readonly Task _forwarding;
        long _writesCompleted;

        internal ForwardedOutput(TextWriter writer, TimeProvider clock, CancellationToken cancellationToken)
        {
            _clock = clock;

            // Never hold up progress reporting or draining a child pipe on the caller's output device.
            _forwarding = Task.Run(() => ForwardAsync(writer, cancellationToken));
        }

        internal void Write(string line) => _messages.Writer.TryWrite(line);

        internal async Task FinishAsync(CancellationToken cancellationToken)
        {
            _messages.Writer.Complete();
            var writesCompleted = Interlocked.Read(ref _writesCompleted);
            while (true)
            {
                try
                {
                    await _forwarding.WaitAsync(TimeSpan.FromSeconds(5), _clock, cancellationToken);
                    return;
                }
                catch (TimeoutException)
                {
                    var current = Interlocked.Read(ref _writesCompleted);
                    if (current == writesCompleted)
                    {
                        // The caller is not reading this stream. Keep waiting if any output has been forwarded.
                        return;
                    }

                    writesCompleted = current;
                }
            }
        }

        async Task ForwardAsync(TextWriter writer, CancellationToken cancellationToken)
        {
            await foreach (var text in _messages.Reader.ReadAllAsync(cancellationToken))
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                try
                {
                    await WriteLineAsync(writer, text.AsMemory(), cancellationToken);
                }
                catch (IOException)
                {
                    // The caller can close its output (for example, when piping through head).
                }
            }
        }

        async Task WriteLineAsync(TextWriter writer, ReadOnlyMemory<char> text, CancellationToken cancellationToken)
        {
            // Count progress for large lines even if a slow reader has not reached the newline yet.
            const int chunkSize = 1024;
            while (text.Length > chunkSize)
            {
                await writer.WriteAsync(text[..chunkSize], cancellationToken);
                Interlocked.Increment(ref _writesCompleted);
                text = text[chunkSize..];
            }

            await writer.WriteLineAsync(text, cancellationToken);
            Interlocked.Increment(ref _writesCompleted);
        }
    }
}
