// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text;
using Cratis.Cli.Commands.Screenplay;
using Cratis.Stage.Rendering.Cratis;

namespace Cratis.Cli.Commands.Render;

/// <summary>
/// Reads the origin contracts projects and manifests given with <c language="shell">--origin-contracts PROJECT=MANIFEST</c>.
/// </summary>
internal static class OriginContractsFiles
{
    /// <summary>
    /// The hint shown with values that cannot be used.
    /// </summary>
    internal const string Hint = "Use --origin-contracts <PROJECT=MANIFEST>, such as ./Shipping/Shipping.Events.Contracts/Shipping.Events.Contracts.csproj=./Shipping/Shipping.Events.Contracts/Shipping.Events.Contracts.json";

    /// <summary>
    /// The largest manifest that is read, matching Stage's own limit.
    /// </summary>
    internal const int MaximumBytes = 1024 * 1024;

    const string Option = "--origin-contracts";
    const string Separator = ".csproj=";

    static readonly UTF8Encoding _utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Reads every value, then lets Stage check the imports together.
    /// </summary>
    /// <param name="values">The values as typed, in command-line order.</param>
    /// <param name="currentDirectory">The directory relative paths start from.</param>
    /// <param name="destination">The full path of the publication destination.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The imports, or the first value that cannot be read, or every problem Stage finds.</returns>
    internal static async Task<OriginContractsReadResult> Read(IReadOnlyList<string> values, string currentDirectory, string destination, CancellationToken cancellationToken)
    {
        var imports = ImmutableArray.CreateBuilder<OriginContractsImport>(values.Count);
        foreach (var value in values)
        {
            var (import, error, notFound) = await ReadImport(value, currentDirectory, destination, cancellationToken);
            if (import is null)
            {
                return OriginContractsReadResult.Refused($"{Describe(value)}: {error}", notFound);
            }

            imports.Add(import);
        }

        var accepted = imports.ToImmutable();
        var problems = CratisRendering.CheckOriginContracts(accepted);
        return problems.IsEmpty
            ? new(accepted, [])
            : new([], [.. problems.Select(problem => new ScreenplayDiagnostic(
                ScreenplayDiagnosticSeverity.Error,
                problem.Code,
                $"{(problem.Import is { } position ? Describe(values[position]) : Option)}: {problem.Message}",
                null))]);
    }

    /// <summary>
    /// Splits a value after the first <c language="text">.csproj</c> that is followed by an equals sign, so either path may contain one.
    /// </summary>
    /// <param name="value">The value as typed.</param>
    /// <param name="project">The project path.</param>
    /// <param name="manifest">The manifest path.</param>
    /// <returns>Whether the value has both parts.</returns>
    internal static bool TrySplit(string value, out string project, out string manifest)
    {
        project = manifest = string.Empty;
        var separator = value.IndexOf(Separator, StringComparison.OrdinalIgnoreCase);
        var end = separator + Separator.Length;
        if (separator < 0 || end == value.Length)
        {
            return false;
        }

        project = value[..(end - 1)];
        manifest = value[end..];
        return true;
    }

    /// <summary>
    /// Reads bounded bytes without trusting stream length, including short reads and concurrent growth.
    /// </summary>
    /// <param name="stream">The manifest stream, owned by the caller.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The bytes, or null when there are more than <see cref="MaximumBytes"/>.</returns>
    internal static async Task<byte[]?> Read(Stream stream, CancellationToken cancellationToken)
    {
        await using var bytes = new MemoryStream();
        var buffer = new byte[65536];
        while (true)
        {
            var remaining = MaximumBytes - checked((int)bytes.Length);
            var read = await stream.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, remaining + 1)), cancellationToken);
            if (read > remaining)
            {
                return null;
            }

            if (read == 0)
            {
                return bytes.ToArray();
            }

            await bytes.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
    }

    /// <summary>
    /// Reads a regular file of at most <see cref="MaximumBytes"/>.
    /// </summary>
    /// <param name="path">The full path.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The bytes, or null when the file is larger.</returns>
    internal static async Task<byte[]?> ReadBounded(string path, CancellationToken cancellationToken)
    {
        using var handle = WorkspaceFile.Open(path, cancellationToken);

        // As for workspace input, nothing may reopen the path after the opened handle passed the regular-file check.
        await using var stream = new FileStream(handle, FileAccess.Read, 65536, isAsync: OperatingSystem.IsWindows());
        return await Read(stream, cancellationToken);
    }

    static async Task<(OriginContractsImport? Import, string? Error, bool NotFound)> ReadImport(string value, string currentDirectory, string destination, CancellationToken cancellationToken)
    {
        if (!TrySplit(value, out var typedProject, out var typedManifest))
        {
            return (null, "expected PROJECT=MANIFEST, where PROJECT ends with .csproj and MANIFEST is not empty.", false);
        }

        try
        {
            var project = Path.GetFullPath(typedProject, currentDirectory);

            // Stage wants the path from the consumer's project file. This assumes the single-project layout, where that file is
            // directly in the destination, and must change if the CLI ever sets Stage's ServiceLayout.
            var relative = Path.GetRelativePath(destination, project);
            if (Path.IsPathRooted(relative))
            {
                return (null, "the origin project must be on the same drive as --destination.", false);
            }

            if (!File.Exists(project))
            {
                return (null, "the origin project file was not found.", true);
            }

            var bytes = await ReadBounded(Path.GetFullPath(typedManifest, currentDirectory), cancellationToken);

            // A backslash is an ordinary file name character outside Windows, so it is left there for Stage to refuse.
            return bytes is null
                ? (null, "the manifest is larger than 1 MiB.", false)
                : (new(OperatingSystem.IsWindows() ? relative.Replace('\\', '/') : relative, Decode(bytes)), null, false);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return (null, "the manifest file was not found.", true);
        }
        catch (DecoderFallbackException)
        {
            return (null, "the manifest is not valid UTF-8.", false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return (null, "the manifest is not a readable regular file, or a path is not valid.", false);
        }
    }

    static string Decode(byte[] bytes)
    {
        ReadOnlySpan<byte> text = bytes;
        return _utf8.GetString(text.StartsWith(Encoding.UTF8.Preamble) ? text[Encoding.UTF8.Preamble.Length..] : text);
    }

    static string Describe(string value) => $"{Option} '{value}'";
}
