// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Cli.Commands.Screenplay;
using Cratis.Scene.Engine.Packages;
using Cratis.Scene.Screenplay.Forward;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Stage.Contracts.Rendering;
using Cratis.Stage.Contracts.Semantics;
using Cratis.Stage.Rendering.Cratis;

namespace Cratis.Cli.Commands.Render;

/// <summary>
/// Defines one statically reviewed renderer target bundled with the CLI.
/// </summary>
internal interface IRenderTarget
{
    /// <summary>
    /// Gets the stable command-line target name.
    /// </summary>
    string Name { get; }

    /// <summary>Gets the newest semantic version explicitly admitted by this target.</summary>
    SemanticVersion NewestAdmittedSemanticVersion { get; }

    /// <summary>Gets whether reducer conventions and migration evidence belong to this target.</summary>
    bool UsesCratisConventions { get; }

    /// <summary>
    /// Gets whether this target supports Stage's strict acceptance contract.
    /// </summary>
    bool SupportsStrictAcceptance { get; }

    /// <summary>Checks the target's semantic version admission.</summary>
    /// <param name="version">The compiled version.</param>
    /// <returns>A refusal, or null when admitted.</returns>
    ScreenplayDiagnostic? CheckSemanticVersion(SemanticVersion version);

    /// <summary>Plans the target's scaffold for a fresh scoped destination.</summary>
    /// <param name="options">Application-wide scaffold names.</param>
    /// <returns>The scaffold plan, or null when this target adds no scaffold.</returns>
    CratisPlanResult? PlanScaffold(CratisPlanOptions options);

    /// <summary>Checks target-specific destination compatibility.</summary>
    /// <param name="plan">The planned artifacts.</param>
    /// <param name="readExisting">Reads an existing destination artifact safely.</param>
    /// <returns>A refusal, or null when compatible.</returns>
    RenderPublicationRefusal? CheckPublication(ArtifactRenderPlan plan, Func<string, string?> readExisting);

    /// <summary>Plans with the exact compiler requirements, verified bodies and attachment-loader diagnostics.</summary>
    /// <param name="compilation">The semantic compilation, including syntax-only authoring metadata.</param>
    /// <param name="executionPlan">The admitted execution plan.</param>
    /// <param name="projectName">The generated project name.</param>
    /// <param name="rootNamespace">The generated root namespace.</param>
    /// <param name="requirements">Requirements emitted by this compilation.</param>
    /// <param name="contents">Resolved bodies keyed by requirement id.</param>
    /// <param name="typedContextDescriptors">Typed contexts from the same compilation as the requirements.</param>
    /// <param name="attachmentDiagnostics">File attachment warnings.</param>
    /// <param name="warnings">Receives warnings about optional rendering inputs the target had to leave out.</param>
    /// <param name="scene">The authored Scene composition translated from the same source documents, when one exists.</param>
    /// <param name="selection">The resolved scopes, or null for the application.</param>
    /// <param name="approvedPackages">The custom runtime packages the application approved, or null for none.</param>
    /// <param name="releaseBaseline">The whole-application release-baseline assessment, or null when not supplied.</param>
    /// <param name="renderingInput">The resolved destination rendering input, or null for the target default.</param>
    /// <param name="migrations">The classic reducer migrations to plan, or null for none.</param>
    /// <param name="fileHeader">The plain-text lines every generated code file starts with, or default for no header.</param>
    /// <param name="strings">The companion strings files of the model, or null for none.</param>
    /// <param name="strict">Whether degradation fails acceptance without blocking safe publication; unsupported targets warn and ignore it.</param>
    /// <param name="repositoryRoot">Whether the scaffold owns a fresh repository root.</param>
    /// <param name="modelRoot">The physical folder of the model root the documents came from, or null when they did not come from one.</param>
    /// <param name="profileVersion">The scaffold profile version to render with, or null for the target default.</param>
    /// <param name="destination">The physical publication destination, or null when source line mapping cannot be resolved.</param>
    /// <param name="exclusions">Compiler exclusions for the selected authored subtree.</param>
    /// <param name="originContracts">The checked event contracts projects of other applications, or default for none.</param>
    /// <returns>The immutable artifact plan.</returns>
    ArtifactRenderPlan Plan(
        SemanticCompilation compilation,
        SemanticExecutionPlan executionPlan,
        string? projectName,
        string? rootNamespace,
        ImmutableArray<SemanticImplementationRequirement> requirements,
        ImmutableDictionary<string, string> contents,
        ImmutableArray<SemanticTypedContextDescriptor> typedContextDescriptors,
        ImmutableArray<Diagnostic> attachmentDiagnostics,
        ICollection<ScreenplayDiagnostic> warnings,
        SceneApplication? scene = null,
        RenderSelection? selection = null,
        ApprovedPackageSet? approvedPackages = null,
        ReleaseBaselineAssessment? releaseBaseline = null,
        ArtifactRenderInput? renderingInput = null,
        IReadOnlyList<ReducerMigrationEvidence>? migrations = null,
        ImmutableArray<string> fileHeader = default,
        RenderStringsCatalog? strings = null,
        bool strict = false,
        bool repositoryRoot = false,
        string? modelRoot = null,
        string? profileVersion = null,
        string? destination = null,
        ImmutableArray<SemanticExclusion> exclusions = default,
        ImmutableArray<OriginContractsImport> originContracts = default);
}
