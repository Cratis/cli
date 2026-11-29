// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Cratis.Cli.Extensions.Verification.Frontend;

internal sealed class NodeRunner : INodeRunner
{
    const int OutputLimit = 64 * 1024;
    static readonly TimeSpan _cleanupGrace = TimeSpan.FromSeconds(1);

    public async Task<NodeResult> Run(IReadOnlyList<string> arguments, string workspace, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var executable = FindExecutable();
        if (executable is null) return new(null);

        using var process = new Process { StartInfo = StartInfo(executable, arguments, workspace) };
        try
        {
            process.Start();
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode is 2 or 3 && !File.Exists(executable))
        {
            return new(null);
        }

        process.StandardInput.Close();
        var output = Drain(process.StandardOutput, cancellationToken);
        var error = Drain(process.StandardError, cancellationToken);
        var exit = process.WaitForExitAsync();
        var completion = Task.WhenAll(output, error, exit);
        try
        {
            await completion.WaitAsync(cancellationToken);
        }
        finally
        {
            if (!completion.IsCompletedSuccessfully)
            {
                Kill(process);
                try
                {
                    await completion.WaitAsync(_cleanupGrace);
                }
                catch (Exception exception) when (exception is TimeoutException or OperationCanceledException or IOException)
                {
                    // The original failure determines the result. Disposing the process closes its pipes.
                }
            }
        }

        var stdout = await output;
        return new(process.ExitCode, stdout.Text, stdout.Truncated || (await error).Truncated);
    }

    internal static string? FindExecutable()
    {
        var name = OperatingSystem.IsWindows() ? "node.exe" : "node";
        return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(Path.IsPathFullyQualified)
            .Select(directory => Path.Combine(directory, name))
            .FirstOrDefault(File.Exists);
    }

    static ProcessStartInfo StartInfo(string executable, IReadOnlyList<string> arguments, string workspace)
    {
        var info = new ProcessStartInfo(executable)
        {
            WorkingDirectory = workspace,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        info.Environment.Clear();
        foreach (var key in new[] { "HOME", "USERPROFILE", "TMPDIR", "TMP", "TEMP" }) info.Environment[key] = workspace;
        if (OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("SystemRoot") is { } systemRoot)
        {
            info.Environment["SystemRoot"] = systemRoot;
        }

        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        return info;
    }

    static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or AggregateException)
        {
            // The process might have exited concurrently, or a descendant might have detached.
        }
    }

    static async Task<(string Text, bool Truncated)> Drain(StreamReader reader, CancellationToken cancellationToken)
    {
        var buffer = new char[4096];
        var output = new StringBuilder();
        var truncated = false;
        while (await reader.ReadAsync(buffer.AsMemory(), cancellationToken) is var count && count != 0)
        {
            var admitted = Math.Min(count, OutputLimit - output.Length);
            output.Append(buffer, 0, admitted);
            truncated |= admitted != count;
        }

        return (output.ToString(), truncated);
    }
}
