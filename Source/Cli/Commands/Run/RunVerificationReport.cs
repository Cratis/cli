// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// The single JSON document `cratis run --verify` writes.
/// </summary>
/// <param name="Schema">The schema identifier. Fields are only ever added to it.</param>
/// <param name="Path">The model that was verified.</param>
/// <param name="Ok">Whether the verification passed, independently of cleanup. This is authoritative.</param>
/// <param name="FailedStep">The first verification step that failed, when one did.</param>
/// <param name="ExitCode">The process exit code, which names the failed verification step's category.</param>
/// <param name="DurationMs">How long the whole verification took, in milliseconds.</param>
/// <param name="TimeoutSeconds">The budget the verification was given up to and including the specifications and smoke calls.</param>
/// <param name="Stage">The sandbox, when one was started.</param>
/// <param name="Steps">The steps in the order they run.</param>
internal sealed record RunVerificationReport(
    string Schema,
    string Path,
    bool Ok,
    string? FailedStep,
    int ExitCode,
    long DurationMs,
    int TimeoutSeconds,
    VerifyStage? Stage,
    IReadOnlyList<VerifyStep> Steps)
{
    internal const string SchemaName = "cratis.run.verify/1";
}

/// <summary>
/// The sandbox a verification started.
/// </summary>
/// <param name="Image">The Stage image.</param>
/// <param name="Engine">The runtime engine.</param>
/// <param name="Container">The container name.</param>
/// <param name="Api">The Stage API address.</param>
internal sealed record VerifyStage(string Image, string Engine, string Container, string Api);

/// <summary>
/// The first problem a step found.
/// </summary>
/// <param name="Code">A stable code.</param>
/// <param name="Message">What went wrong.</param>
/// <param name="Location">Where in the model it points, when it points anywhere.</param>
internal sealed record VerifyError(string Code, string Message, string? Location = null);

/// <summary>
/// One diagnostic a step reports.
/// </summary>
/// <param name="Severity">error, warning or info.</param>
/// <param name="Code">The diagnostic code.</param>
/// <param name="Message">What it reports.</param>
/// <param name="Location">Where it points, when it points anywhere.</param>
/// <param name="Subject">The artifact it is about, when it names one.</param>
internal sealed record VerifyDiagnostic(string Severity, string Code, string Message, string? Location = null, string? Subject = null);

/// <summary>
/// The diagnostics of a step, counted and listed.
/// </summary>
/// <param name="Errors">How many errors.</param>
/// <param name="Warnings">How many warnings.</param>
/// <param name="Information">How many informational diagnostics.</param>
/// <param name="Items">The diagnostics.</param>
internal sealed record VerifyDiagnostics(int Errors, int Warnings, int Information, IReadOnlyList<VerifyDiagnostic> Items)
{
    internal static VerifyDiagnostics Of(IReadOnlyList<VerifyDiagnostic> items) => new(
        items.Count(item => item.Severity == "error"),
        items.Count(item => item.Severity == "warning"),
        items.Count(item => item.Severity != "error" && item.Severity != "warning"),
        items);
}

/// <summary>
/// One failing specification.
/// </summary>
/// <param name="Address">The dotted specification address.</param>
/// <param name="Failures">What did not hold.</param>
internal sealed record VerifySpecificationFailure(string Address, IReadOnlyList<string> Failures);

/// <summary>
/// One command or query call made on the running Stage.
/// </summary>
/// <param name="Kind">command or query.</param>
/// <param name="Name">The name that was asked for.</param>
/// <param name="Route">The route the call went to, when the name was known.</param>
/// <param name="HttpStatus">The HTTP status.</param>
/// <param name="Ok">Whether the call succeeded.</param>
/// <param name="IsSuccess">The result's own success flag, when it has one.</param>
/// <param name="ValidationMessages">The validation messages the result carries.</param>
/// <param name="ExceptionMessages">The exception messages the result carries.</param>
/// <param name="Body">The response body, truncated.</param>
/// <param name="BodyTruncated">Whether the body was cut.</param>
/// <param name="Error">Why the call was not made or failed before an answer.</param>
internal sealed record VerifyCall(
    string Kind,
    string Name,
    string? Route,
    int? HttpStatus,
    bool Ok,
    bool? IsSuccess,
    IReadOnlyList<string>? ValidationMessages,
    IReadOnlyList<string>? ExceptionMessages,
    string? Body,
    bool? BodyTruncated,
    string? Error);

/// <summary>
/// One step of the verification. Fields that do not apply to a step are left out of the document.
/// </summary>
internal sealed record VerifyStep
{
    internal const string Passed = "passed";
    internal const string Failed = "failed";
    internal const string Skipped = "skipped";

    /// <summary>
    /// Gets the step name: compile, admission, ready, specs, smoke or stop.
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Gets passed, failed or skipped.
    /// </summary>
    public string Status { get; init; } = Passed;

    /// <summary>
    /// Gets a value indicating whether the step did not fail.
    /// </summary>
    public bool Ok => Status != Failed;

    /// <summary>
    /// Gets how long the step took, in milliseconds.
    /// </summary>
    public long DurationMs { get; init; }

    /// <summary>
    /// Gets the first problem, present only when the step failed.
    /// </summary>
    public VerifyError? Error { get; init; }

    /// <summary>
    /// Gets the diagnostics the step produced.
    /// </summary>
    public VerifyDiagnostics? Diagnostics { get; init; }

    /// <summary>
    /// Gets the render target, for the admission step.
    /// </summary>
    public string? Target { get; init; }

    /// <summary>
    /// Gets the target's refusals, for the admission step.
    /// </summary>
    public IReadOnlyList<object>? Refusals { get; init; }

    /// <summary>
    /// Gets the artifacts the Stage reported without refusing the model, for the ready step.
    /// </summary>
    public IReadOnlyList<VerifyDiagnostic>? Warnings { get; init; }

    /// <summary>
    /// Gets the specification outcome, for the specs step.
    /// </summary>
    public string? Outcome { get; init; }

    /// <summary>
    /// Gets how many specifications were selected.
    /// </summary>
    public int? Selected { get; init; }

    /// <summary>
    /// Gets how many specifications passed.
    /// </summary>
    [JsonPropertyName("passed")]
    public int? PassedCount { get; init; }

    /// <summary>
    /// Gets how many specifications failed.
    /// </summary>
    [JsonPropertyName("failed")]
    public int? FailedCount { get; init; }

    /// <summary>
    /// Gets how many specifications the evaluator could not run.
    /// </summary>
    public int? Unsupported { get; init; }

    /// <summary>
    /// Gets the failing specifications.
    /// </summary>
    public IReadOnlyList<VerifySpecificationFailure>? Failures { get; init; }

    /// <summary>
    /// Gets why the step did nothing, when it was asked for nothing.
    /// </summary>
    public string? SkippedReason { get; init; }

    /// <summary>
    /// Gets the calls the smoke step made.
    /// </summary>
    public IReadOnlyList<VerifyCall>? Calls { get; init; }

    /// <summary>
    /// Gets the container the stop step stopped.
    /// </summary>
    public string? Container { get; init; }

    /// <summary>
    /// Gets whether the container was confirmed gone.
    /// </summary>
    public bool? Stopped { get; init; }

    /// <summary>
    /// Gets the exit code the step asks for when it failed. It is not part of the document.
    /// </summary>
    [JsonIgnore]
    public int ExitCode { get; init; }

    internal static VerifyStep Failure(string name, int exitCode, VerifyError error, VerifyDiagnostics? diagnostics = null) =>
        new() { Name = name, Status = Failed, ExitCode = exitCode, Error = error, Diagnostics = diagnostics };

    internal static VerifyStep Skip(string name, string? reason = null) => new() { Name = name, Status = Skipped, SkippedReason = reason };
}
