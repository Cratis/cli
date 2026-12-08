// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Describes how to fix a diagnostic: a valid form of the construct and a short explanation of it.
/// </summary>
/// <param name="Example">A valid example of the construct, when the compiler has one; may span several lines.</param>
/// <param name="Hint">A short explanation of the valid form, when the compiler has one.</param>
public record ScreenplayDiagnosticGuidance(string? Example, string? Hint)
{
    /// <summary>
    /// Reads the guidance the compiler attached to a diagnostic.
    /// </summary>
    /// <param name="diagnostic">The compiler diagnostic.</param>
    /// <returns>The guidance; <see langword="null"/> when the compiler attached none.</returns>
    internal static ScreenplayDiagnosticGuidance? Of(Cratis.Screenplay.Diagnostics.Diagnostic diagnostic) =>
        diagnostic.Guidance is { } guidance ? new(guidance.Example, guidance.Hint) : null;
}
