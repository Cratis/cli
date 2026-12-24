// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Cli.Commands.Screenplay;
using Cratis.Stage.Rendering.Cratis;

namespace Cratis.Cli.Commands.Render;

/// <summary>
/// Holds the imports read from <c language="shell">--origin-contracts</c>, or the problems that refused them.
/// </summary>
/// <param name="Imports">The accepted imports in command-line order; empty when refused.</param>
/// <param name="Diagnostics">The problems; empty when accepted.</param>
/// <param name="NotFound">Whether the refusal is a missing project or manifest file.</param>
internal sealed record OriginContractsReadResult(ImmutableArray<OriginContractsImport> Imports, ImmutableArray<ScreenplayDiagnostic> Diagnostics, bool NotFound = false)
{
    /// <summary>
    /// The diagnostic code of the refusals the CLI makes itself. Stage's refusals keep their own code.
    /// </summary>
    internal const string RefusalCode = "CLI-RENDER-040";

    /// <summary>
    /// Gets the result of a render without the option.
    /// </summary>
    internal static OriginContractsReadResult None { get; } = new([], []);

    /// <summary>
    /// Creates a refusal made by the CLI.
    /// </summary>
    /// <param name="message">The reason.</param>
    /// <param name="notFound">Whether a named file is missing.</param>
    /// <returns>The refusal.</returns>
    internal static OriginContractsReadResult Refused(string message, bool notFound = false) =>
        new([], [new(ScreenplayDiagnosticSeverity.Error, RefusalCode, message, null)], notFound);
}
