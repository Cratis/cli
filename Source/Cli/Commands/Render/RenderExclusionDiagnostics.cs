// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Cli.Commands.Screenplay;
using Cratis.Screenplay.Semantics;
using Cratis.Stage.Contracts.Rendering;

namespace Cratis.Cli.Commands.Render;

/// <summary>
/// Reports the units that default-mode rendering left out because Screenplay binding refused them.
/// </summary>
internal static class RenderExclusionDiagnostics
{
    /// <summary>The code reported for each excluded unit.</summary>
    public const string ExcludedCode = "CLI-RENDER-037";

    /// <summary>The code reported once as the summary of all excluded units.</summary>
    public const string SummaryCode = "CLI-RENDER-038";

    /// <summary>The code reported when a scope names an excluded unit.</summary>
    public const string ScopeCode = "CLI-RENDER-039";

    static readonly string[] _scopeKinds = ["module", "feature", "slice"];

    /// <summary>
    /// Creates one warning for each exclusion and a summary of how many slices were left out.
    /// </summary>
    /// <param name="exclusions">The exclusions that apply to the render.</param>
    /// <param name="renderedSlices">The number of slices in the model that was rendered.</param>
    /// <returns>The diagnostics to report.</returns>
    public static IEnumerable<ScreenplayDiagnostic> Describe(ImmutableArray<SemanticExclusion> exclusions, int renderedSlices)
    {
        if (exclusions.IsDefaultOrEmpty)
        {
            yield break;
        }

        foreach (var exclusion in exclusions)
        {
            var codes = string.Join(", ", exclusion.Diagnostics.Select(diagnostic => diagnostic.Code).Distinct(StringComparer.Ordinal));
            var because = exclusion.DependsOn.IsDefaultOrEmpty
                ? string.Empty
                : $" because {string.Join(", ", exclusion.DependsOn.Select(dependency => $"{dependency.Kind} '{dependency.Address}'"))} is excluded";
            var location = exclusion.Diagnostics.IsDefaultOrEmpty ? null : exclusion.Diagnostics[0].Location.Path;
            yield return new(
                ScreenplayDiagnosticSeverity.Warning,
                ExcludedCode,
                $"{exclusion.Kind} '{exclusion.Address}' was excluded from the render ({codes}){because}. Remedy: fix the listed Screenplay diagnostics (run `cratis screenplay validate`), then re-render; files previously rendered for it are kept.",
                location);
        }

        var slices = exclusions.Count(exclusion => exclusion.Kind == SemanticExclusionKind.Slice);
        var specifications = exclusions.Count(exclusion => exclusion.Kind == SemanticExclusionKind.Specification);
        var summary = $"Excluded {slices} of {slices + renderedSlices} slices";
        if (specifications > 0)
        {
            summary += $" and {specifications} specifications";
        }
        summary += ". Stale files are kept, not removed, and are pruned on the next render without exclusions";
        yield return new(ScreenplayDiagnosticSeverity.Information, SummaryCode, summary, null);
    }

    /// <summary>
    /// Reports an error for each scope that names an excluded unit and returns the scopes that remain to be resolved.
    /// </summary>
    /// <param name="scopes">The requested scopes.</param>
    /// <param name="exclusions">The exclusions of the compiled model.</param>
    /// <param name="addresses">The addresses of the compiled model; a scope that resolves there is not excluded.</param>
    /// <param name="diagnostics">The diagnostics to add the errors to.</param>
    /// <returns>The scopes that do not name an excluded unit.</returns>
    public static string[] RejectExcludedScopes(string[] scopes, ImmutableArray<SemanticExclusion> exclusions, SemanticAddressIndex addresses, ICollection<ScreenplayDiagnostic> diagnostics)
    {
        if (exclusions.IsDefaultOrEmpty)
        {
            return scopes;
        }

        var live = addresses.Sources.Where(source => _scopeKinds.Contains(source.Kind, StringComparer.Ordinal)).Select(source => source.Address).ToHashSet(StringComparer.Ordinal);
        var remaining = new List<string>();
        foreach (var scope in scopes)
        {
            var path = scope.Replace('.', '/');
            if (live.Contains(path))
            {
                remaining.Add(scope);
                continue;
            }

            var excluded = exclusions.FirstOrDefault(exclusion => path.Equals(exclusion.Address, StringComparison.Ordinal) ||
                path.StartsWith($"{exclusion.Address}/", StringComparison.Ordinal));
            if (excluded is null)
            {
                remaining.Add(scope);
                continue;
            }

            var codes = string.Join(", ", excluded.Diagnostics.Select(diagnostic => diagnostic.Code).Distinct(StringComparer.Ordinal));
            diagnostics.Add(new(
                ScreenplayDiagnosticSeverity.Error,
                ScopeCode,
                $"--scope '{scope}' names {excluded.Kind} '{excluded.Address}', which was excluded from the render ({codes}). Fix the Screenplay diagnostics or render without this scope.",
                scope));
        }
        return [.. remaining];
    }

    /// <summary>
    /// Removes the renderer's own warning for an exclusion that this CLI already reports.
    /// </summary>
    /// <param name="diagnostics">The renderer diagnostics.</param>
    /// <param name="exclusions">The exclusions that were reported.</param>
    /// <returns>The renderer diagnostics without the duplicates.</returns>
    public static IEnumerable<ArtifactRenderDiagnostic> WithoutDuplicates(IEnumerable<ArtifactRenderDiagnostic> diagnostics, ImmutableArray<SemanticExclusion> exclusions) =>
        exclusions.IsDefaultOrEmpty
            ? diagnostics
            : diagnostics.Where(diagnostic => diagnostic.Code != ArtifactRenderDegradationCodes.UnsupportedConstruct ||
                !exclusions.Any(exclusion => diagnostic.Message.StartsWith($"{exclusion.Kind} '{exclusion.Address}' excluded from the executable model", StringComparison.Ordinal)));
}
