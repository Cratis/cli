// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text;

namespace Cratis.Cli.Commands.Build;

/// <summary>
/// What a process the host ran came to.
/// </summary>
/// <param name="ExitCode">Its exit code.</param>
/// <param name="Output">What it wrote to its standard output.</param>
/// <param name="Error">What it wrote to its standard error.</param>
public sealed record BuildProcessResult(int ExitCode, string Output, string Error);

/// <summary>
/// Runs the processes the host starts: agents, generators, verification commands and Git.
/// </summary>
public static class BuildProcess
{
    /// <summary>
    /// Runs a program with arguments and waits for it.
    /// </summary>
    /// <param name="program">The program.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <param name="workingDirectory">Where it runs.</param>
    /// <param name="environment">Environment values to add.</param>
    /// <param name="input">What to write to its standard input, or <see langword="null"/>.</param>
    /// <param name="onLine">Receives each line of output as it is written, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Kills the process and its children.</param>
    /// <returns>What it came to.</returns>
    public static Task<BuildProcessResult> Run(
        string program,
        IEnumerable<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment = null,
        string? input = null,
        Action<string>? onLine = null,
        CancellationToken cancellationToken = default) => Execute(BuildChildEnvironment.Start(program, arguments, workingDirectory, environment), input, onLine, cancellationToken);

    /// <summary>
    /// Runs a command line through the platform's shell, the way a kit's verification commands and an exec hook are written.
    /// </summary>
    /// <param name="command">The command line.</param>
    /// <param name="workingDirectory">Where it runs.</param>
    /// <param name="environment">Environment values to add.</param>
    /// <param name="onLine">Receives each line of output, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Kills the command.</param>
    /// <returns>What it came to.</returns>
    public static Task<BuildProcessResult> Shell(
        string command,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment = null,
        Action<string>? onLine = null,
        CancellationToken cancellationToken = default) =>
        OperatingSystem.IsWindows()
            ? Run("cmd.exe", ["/d", "/s", "/c", command], workingDirectory, environment, null, onLine, cancellationToken)
            : Run("/bin/sh", ["-c", command], workingDirectory, environment, null, onLine, cancellationToken);

    internal static async Task<BuildProcessResult> Execute(ProcessStartInfo start, string? input, Action<string>? onLine, CancellationToken cancellationToken, bool preserveOutput = false)
    {
        using var process = new Process { StartInfo = start };
        var output = new StringBuilder();
        var error = new StringBuilder();
        process.OutputDataReceived += (_, line) => Append(output, line.Data, onLine);
        process.ErrorDataReceived += (_, line) => Append(error, line.Data, onLine);

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            return new(127, string.Empty, $"{start.FileName} could not be started: {exception.Message}");
        }

        // A machine-readable response may distinguish CR/LF or an initial BOM from the expected value.
        using var exactOutput = preserveOutput
            ? new StreamReader(process.StandardOutput.BaseStream, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: false, leaveOpen: true)
            : null;
        var rawOutput = exactOutput?.ReadToEndAsync(cancellationToken);
        if (!preserveOutput) process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        // Kill the reader even if an in-flight OS pipe write cannot itself be interrupted by the token.
        await using var stopOnCancellation = cancellationToken.UnsafeRegister(static state => Stop((Process)state!), process);
        await using var inputPipe = process.StandardInput.BaseStream;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (input is not null)
            {
                await process.StandardInput.WriteAsync(input.AsMemory(), cancellationToken);
                await process.StandardInput.FlushAsync(cancellationToken);
            }

            process.StandardInput.Close();
            await process.WaitForExitAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return new(process.ExitCode, rawOutput is null ? output.ToString() : await rawOutput, error.ToString());
        }
        catch (IOException)
        {
            Stop(process);
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
    }

    static void Stop(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // The process may exit concurrently. Do not replace the cancellation or I/O failure.
        }
    }

    static void Append(StringBuilder builder, string? line, Action<string>? onLine)
    {
        if (line is null) return;
        lock (builder)
        {
            builder.AppendLine(line);
        }

        onLine?.Invoke(line);
    }
}
