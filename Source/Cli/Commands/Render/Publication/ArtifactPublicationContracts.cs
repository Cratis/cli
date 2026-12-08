// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Semantics;
using Cratis.Stage.Contracts.Rendering;
using Cratis.Stage.Rendering.Cratis;

namespace Cratis.Cli.Commands.Render.Publication;

/// <summary>
/// Defines crash recovery and safe artifact publication.
/// </summary>
internal interface IArtifactPublication
{
    /// <summary>
    /// Recovers an interrupted prior publication at a destination.
    /// </summary>
    /// <param name="destination">The resolved destination.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><see langword="true"/> when interrupted state was recovered or completed.</returns>
    Task<bool> Recover(string destination, CancellationToken cancellationToken);

    /// <summary>
    /// Checks publication against the destination without writing or recovering interrupted state.
    /// </summary>
    /// <param name="request">The publication request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The per-path decisions and pending recovery status.</returns>
    Task<ArtifactPublicationCheckResult> Check(ArtifactPublicationRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Publishes a complete plan through staging and a durable journal.
    /// </summary>
    /// <param name="request">The publication request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The publication result.</returns>
    Task<ArtifactPublicationResult> Publish(ArtifactPublicationRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// The exception that is thrown when publication cannot preserve managed or user-owned files safely.
/// </summary>
/// <param name="message">The unsafe condition.</param>
/// <param name="diagnosticCode">The optional typed render diagnostic.</param>
/// <param name="guidance">The optional guidance on how to resolve the refusal.</param>
internal sealed class UnsafeArtifactPublication(string message, string? diagnosticCode = null, string? guidance = null) : Exception(message)
{
    /// <summary>
    /// Gets the guidance on how to resolve the refusal, when there is any.
    /// </summary>
    public string? Guidance { get; } = guidance;

    /// <summary>
    /// Gets the typed render diagnostic, when the refusal concerns scoped publication.
    /// </summary>
    public string? DiagnosticCode { get; } = diagnosticCode;
}

/// <summary>
/// Represents one safe artifact publication request.
/// </summary>
/// <param name="Plan">The complete publishable artifact plan.</param>
/// <param name="Destination">The resolved destination directory.</param>
/// <param name="Force">Whether modified previously managed active files may be replaced.</param>
internal sealed record ArtifactPublicationRequest(ArtifactRenderPlan Plan, string Destination, bool Force)
{
    /// <summary>
    /// Gets the current model's semantic declaration addresses.
    /// </summary>
    public SemanticAddressIndex SemanticAddresses { get; init; } = SemanticAddressIndex.Empty;

    /// <summary>
    /// Gets every exclusion of the compiled model; files an excluded unit rendered earlier stay managed.
    /// </summary>
    public ImmutableArray<SemanticExclusion> Exclusions { get; init; } = [];

    /// <summary>
    /// Gets the resolved scope selection, or null for the application.
    /// </summary>
    public RenderSelection? Selection { get; init; }

    /// <summary>
    /// Gets the scaffold options for a new scoped destination.
    /// </summary>
    public CratisPlanOptions? ScaffoldOptions { get; init; }

    /// <summary>
    /// Gets a value indicating whether modified scaffold files are kept as they are while the model changes are rendered.
    /// </summary>
    public bool KeepScaffoldEdits { get; init; }

    /// <summary>Gets the target that owns fresh scoped scaffold planning.</summary>
    public IRenderTarget Target { get; init; } = new CratisRenderTarget();
}

/// <summary>
/// Represents the result of one artifact publication.
/// </summary>
/// <param name="Written">The number of created or replaced artifacts.</param>
/// <param name="Removed">The number of unchanged stale managed artifacts removed.</param>
/// <param name="Unchanged">The number of planned artifacts already matching their hash.</param>
/// <param name="Receipt">The successful publication evidence.</param>
/// <param name="Recovered">Whether recovery ran inside publication.</param>
internal sealed record ArtifactPublicationResult(int Written, int Removed, int Unchanged, ArtifactPublicationReceipt Receipt, bool Recovered);
