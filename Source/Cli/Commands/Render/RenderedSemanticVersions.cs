// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Screenplay;
using Cratis.Screenplay.Semantics;

namespace Cratis.Cli.Commands.Render;

/// <summary>
/// Decides which executable semantic model versions <c language="shell">cratis render</c> hands to the bundled renderer.
/// </summary>
/// <remarks>
/// A newer bundled compiler can produce a newer model version than the renderer was built for. Admission is an
/// explicit decision per version, so a package upgrade never lets a model through whose new constructs the
/// renderer would silently drop. Versions newer than the admitted ones are refused here until explicitly
/// reviewed; the renderer diagnoses unsupported constructs within admitted versions. ESM v8 event sources,
/// streams, command routes and specification routes are admitted by the bundled Stage. ESM v9 and v10
/// reach its construct-level admission: unsupported public/foreign events, captures and production route
/// overrides receive typed refusals; reaction identity and observer filters render within their supported subset.
/// ESM v11 lossless Double-mode number literals, v12 enum member numbers, v13 concept compliance,
/// v14 equality query filters, v15 concept generation strategies with freshness scopes and v16 stored event names
/// are admitted by the bundled Stage. ESM v17 no-event expectations and redelivery specifications, and v19 reaction
/// refusal branches reach Stage's construct-level admission; unsupported shapes receive typed refusals.
/// The bundled Stage, built on Screenplay 4.206.0, admits ESM v18 query-error expectations: a specification
/// querying with an out-of-rule key or filter value and expecting then error renders a companion specification
/// asserting the validation failure. Unsupported query and specification shapes receive typed Stage refusals.
/// Stage 4.154.1 admits ESM v20 validation rules on generated concepts, rendering both the New factory and the
/// concept validator. Specifications using rule-bearing generated concepts must pin their generated values;
/// pins failing the rules receive STAGE-ESM-011. Warning and information rules receive STAGE-ESM-038.
/// ESM v21 through v30 are admitted; Stage refuses constructs it does not render with typed STAGE diagnostics.
/// ESM v28 Uuid equality and inequality in require conditions and produces when guards render as Guid
/// comparisons, including protected read paths in require conditions. ESM v29 products in running totals are
/// refused by Stage with STAGE-ESM-050 (Chronicle adds one event property); decimal rules, concept conversions
/// and application toolbar buttons render. ESM v30 commands that append to several event sources render
/// (Stage 4.192.0). Stage 4.201.1, built on Screenplay 4.247.3, renders supported Translate slices and admits the
/// exact ESM v32 pair (typed capture keys). Stage 4.210.2, built on Screenplay 4.258.0, renders ESM v31 anonymous
/// policies as AllowAnonymous and refuses anonymous access mixed with other conditions with STAGE-ESM-015.
/// Stage 4.211.0, built on Screenplay 4.259.0, realizes the authentication and onboarding blocks;
/// Stage 4.212.0 renders the onboarding offering against Box Office and sends the declined sign-up email.
/// Stage 4.214.0 builds on Screenplay 5.1.0 and refuses ESM v36 state machines and workflows with STAGE-ESM-016.
/// Stage 4.216.1, on the same Screenplay 5.1.0, refuses a production that names no event source, on neither the
/// production nor its command, with STAGE-ESM-053 instead of STAGE-ESM-006.
/// Stage 6.106.1, built on Screenplay 7.65.0, audits v33 through v38, v40, v41, v43 through v49, v53 through v85,
/// and v87 through v89. v39, v42, v50 through v52 and v86 stay outside Stage's audit and are refused.
/// Above v32 only those exact versions are admitted; a minor version such as v37.1 is refused until audited.
/// The renderer still diagnoses unsupported constructs within those versions, for example v84 screen-dialog
/// navigation (STAGE-ESM-094) and v82 update-only projection handlers below the root of a projection
/// (STAGE-ESM-093). Commands that record v81 caller identity details from claims render.
/// </remarks>
public static class RenderedSemanticVersions
{
    /// <summary>
    /// The diagnostic code reported for a model version <c language="shell">cratis render</c> does not admit.
    /// </summary>
    public const string NotAdmittedCode = "CLI-RENDER-004";

    static readonly (SemanticVersion From, SemanticVersion To)[] _admittedRanges =
    [
        (SemanticVersion.V1, SemanticVersion.V38),
        (SemanticVersion.V40, SemanticVersion.V41),
        (SemanticVersion.V43, SemanticVersion.V49),
        (SemanticVersion.V53, SemanticVersion.V85),
        (SemanticVersion.V87, SemanticVersion.V89)
    ];

    /// <summary>
    /// Gets the newest model version <c language="shell">cratis render</c> admits.
    /// </summary>
    public static SemanticVersion Newest { get; } = SemanticVersion.V89;

    /// <summary>
    /// Reports a model version <c language="shell">cratis render</c> does not admit.
    /// </summary>
    /// <param name="version">The compiled model's version.</param>
    /// <returns>The blocking diagnostic, or <see langword="null"/> when the version is admitted.</returns>
    public static ScreenplayDiagnostic? Check(SemanticVersion version) => IsAdmitted(version)
        ? null
        : new(
            ScreenplayDiagnosticSeverity.Error,
            NotAdmittedCode,
            $"The model compiles to ESM v{version}, but 'cratis render' admits ESM {string.Join(", ", _admittedRanges.Select(Describe))}. Model versions outside that set require explicit renderer admission, so nothing was planned or published.",
            null);

    static bool IsAdmitted(SemanticVersion version) =>
        SemanticVersion.V32.IsAtLeast(version) ||
        (version.Minor == 0 && _admittedRanges.Any(range => version.IsAtLeast(range.From) && range.To.IsAtLeast(version)));

    static string Describe((SemanticVersion From, SemanticVersion To) range) => $"v{range.From} through v{range.To}";
}
