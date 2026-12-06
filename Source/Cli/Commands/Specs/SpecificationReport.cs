// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Cli.Commands.Specs;

/// <summary>
/// One specification run of a model, in the shape the reference evaluator reports it.
/// </summary>
/// <param name="SourceRevision">The revision of the source the run read.</param>
/// <param name="Outcome">passed, failed, unsupported, unbound or none.</param>
/// <param name="Discovered">Specifications the model holds.</param>
/// <param name="Selected">Specifications the selection covers.</param>
/// <param name="Executed">Selected specifications the evaluator could run.</param>
/// <param name="Passed">Selected specifications that met their expectations.</param>
/// <param name="Failed">Selected specifications that did not.</param>
/// <param name="Unsupported">Selected specifications the evaluator cannot run.</param>
/// <param name="Diagnostics">Executable diagnostics of the model the run read.</param>
/// <param name="Results">One row per selected specification.</param>
internal sealed record SpecificationReport(
    string? SourceRevision,
    string Outcome,
    int Discovered,
    int Selected,
    int Executed,
    int Passed,
    int Failed,
    int Unsupported,
    ImmutableArray<SpecificationDiagnostic> Diagnostics,
    ImmutableArray<SpecificationResult> Results)
{
    /// <summary>
    /// Gets the exit code for the run: 0 passed, 1 a specification failed, 3 nothing conclusive ran.
    /// </summary>
    internal int ExitCode => Outcome switch
    {
        SpecificationOutcome.Passed => 0,
        SpecificationOutcome.Failed => 1,
        _ => 3
    };
}

/// <summary>
/// What a specification report, or one of its rows, concludes.
/// </summary>
internal static class SpecificationOutcome
{
    internal const string Passed = "passed";
    internal const string Failed = "failed";
    internal const string Unsupported = "unsupported";

    /// <summary>
    /// The model does not bind, so no specification could run.
    /// </summary>
    internal const string Unbound = "unbound";

    /// <summary>
    /// The model binds but declares no specifications. The standalone tool calls that a pass; this command does not,
    /// because a run that checked nothing proves nothing.
    /// </summary>
    internal const string Nothing = "none";
}

/// <summary>
/// One executable diagnostic of the model the run read.
/// </summary>
/// <param name="Severity">Information, Warning or Error.</param>
/// <param name="Code">The diagnostic code, for example PLAY0273.</param>
/// <param name="Message">What the diagnostic reports.</param>
/// <param name="Location">Where in the source it points, when it points anywhere.</param>
internal sealed record SpecificationDiagnostic(string Severity, string Code, string Message, SpecificationLocation? Location);

/// <summary>
/// Where a diagnostic points in the model's source.
/// </summary>
/// <param name="Line">The one-based line.</param>
/// <param name="Column">The one-based column.</param>
/// <param name="Path">The document path, relative to the model root.</param>
internal sealed record SpecificationLocation(int Line, int Column, string? Path);

/// <summary>
/// One selected specification's outcome.
/// </summary>
/// <param name="Address">The dotted specification address.</param>
/// <param name="Outcome">passed, failed or unsupported.</param>
/// <param name="Failures">What did not hold, or why the evaluator stopped.</param>
/// <param name="Capability">The capability the evaluator lacks, when the run is unsupported.</param>
/// <param name="Reason">Why that capability is needed, when the run is unsupported.</param>
internal sealed record SpecificationResult(
    string Address,
    string Outcome,
    ImmutableArray<string> Failures,
    string? Capability,
    string? Reason);
