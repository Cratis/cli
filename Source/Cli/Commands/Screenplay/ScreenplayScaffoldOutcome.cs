// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// The result of a scaffold: what was written, or why nothing was.
/// </summary>
/// <param name="ExitCode">The command exit code.</param>
/// <param name="Reason">Why nothing was written, when it was not.</param>
/// <param name="File">The model file the declarations went to, relative to the folder.</param>
/// <param name="Created">Whether the file was created rather than appended to.</param>
/// <param name="Declarations">The declarations written, or proposed on a dry run.</param>
/// <param name="CatalogRevision">The identity catalog revision after the write.</param>
/// <param name="Source">The source proposed on a dry run.</param>
internal sealed record ScreenplayScaffoldOutcome(
    int ExitCode,
    string? Reason,
    string? File,
    bool Created,
    IReadOnlyList<ScaffoldedDeclaration> Declarations,
    string? CatalogRevision,
    string? Source)
{
    /// <summary>
    /// Creates an outcome that wrote nothing.
    /// </summary>
    /// <param name="exitCode">The exit code.</param>
    /// <param name="reason">Why.</param>
    /// <returns>The outcome.</returns>
    internal static ScreenplayScaffoldOutcome Refused(int exitCode, string reason) => new(exitCode, reason, null, false, [], null, null);
}
