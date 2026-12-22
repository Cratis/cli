// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Renders Screenplay diagnostics to standard error, most severe first.
/// </summary>
/// <remarks>
/// Diagnostics always go to standard error. The generated document may be on standard output, and mixing the two
/// would corrupt it — <c language="csharp">cratis screenplay generate &gt; MyApp.play</c> has to keep working.
/// </remarks>
public static partial class ScreenplayDiagnosticsWriter
{
    [GeneratedRegex(@"\b(?:sem1:|file-|sha256:)?[0-9a-fA-F]{64}\b", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex InternalHash { get; }

    [GeneratedRegex(@"\((?:0,-?\d+|-?\d+,0|-\d+,-?\d+|-?\d+,-\d+)\)$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex UnknownCoordinates { get; }

    /// <summary>
    /// Writes the diagnostics to standard error in the given output format.
    /// </summary>
    /// <param name="format">The resolved output format.</param>
    /// <param name="diagnostics">The diagnostics to write.</param>
    public static void Write(string format, IEnumerable<ScreenplayDiagnostic> diagnostics) =>
        Write(format, diagnostics, null);

    /// <summary>
    /// Writes source provenance and diagnostics to standard error in the given output format.
    /// </summary>
    /// <param name="format">The resolved output format.</param>
    /// <param name="diagnostics">The diagnostics to write.</param>
    /// <param name="provenance">Optional source-provider and compatibility provenance.</param>
    public static void Write(
        string format,
        IEnumerable<ScreenplayDiagnostic> diagnostics,
        ScreenplayGenerationProvenance? provenance) =>
        Write(format, new ScreenplayDiagnosticOutput.Selection([.. diagnostics], 0, 0), provenance);

    /// <summary>
    /// Gets the label used for a severity in text output.
    /// </summary>
    /// <param name="severity">The severity to label.</param>
    /// <returns>The label.</returns>
    public static string LabelFor(ScreenplayDiagnosticSeverity severity) => severity switch
    {
        ScreenplayDiagnosticSeverity.Error => "error",
        ScreenplayDiagnosticSeverity.Warning => "warning",
        _ => "info"
    };

    /// <summary>
    /// Gets the heading used for a group of diagnostics of the same severity.
    /// </summary>
    /// <param name="severity">The severity the group holds.</param>
    /// <returns>The heading.</returns>
    public static string GroupHeadingFor(ScreenplayDiagnosticSeverity severity) => severity switch
    {
        ScreenplayDiagnosticSeverity.Error => "errors",
        ScreenplayDiagnosticSeverity.Warning => "warnings",
        _ => "information"
    };

    /// <summary>
    /// Builds the line a single diagnostic is written as in text output.
    /// </summary>
    /// <param name="diagnostic">The diagnostic to write.</param>
    /// <returns>The line.</returns>
    /// <remarks>
    /// The code and the location are both left out when they are absent — a diagnostic about a whole document has
    /// no location, and not every reporting system assigns codes.
    /// </remarks>
    public static string LineFor(ScreenplayDiagnostic diagnostic)
    {
        var location = UnknownCoordinates.Replace(OneLine(diagnostic.Location ?? string.Empty), string.Empty);
        if (InternalHash.IsMatch(location)) location = string.Empty;
        var message = MessageForText(diagnostic.Message);
        var prefix = string.Join(' ', new[] { LabelFor(diagnostic.Severity), OneLine(diagnostic.Code), location }.Where(value => value.Length > 0));
        return $"{prefix}: {message}";
    }

    /// <summary>
    /// Builds the indented lines that show a diagnostic's guidance beneath its message.
    /// </summary>
    /// <param name="diagnostic">The diagnostic to write guidance for.</param>
    /// <returns>The lines; empty when the diagnostic has no guidance.</returns>
    public static IEnumerable<string> GuidanceLinesFor(ScreenplayDiagnostic diagnostic)
    {
        if (diagnostic.Guidance is not { } guidance) yield break;
        if (!string.IsNullOrWhiteSpace(guidance.Hint)) yield return $"    hint: {OneLine(guidance.Hint)}";
        if (string.IsNullOrWhiteSpace(guidance.Example)) yield break;
        yield return "    example:";
        foreach (var line in guidance.Example.ReplaceLineEndings("\n").TrimEnd().Split('\n')) yield return $"      {line}".TrimEnd();
    }

    internal static string MessageForText(string value) => OneLine(InternalHash.Replace(value, "<internal id>"));

    internal static void Write(string format, ScreenplayDiagnosticOutput.Selection selection, ScreenplayGenerationProvenance? provenance)
    {
        if (provenance is null && selection.IsEmpty) return;
        if (IsMachineReadable(format))
        {
            Console.Error.WriteLine(JsonFor(format, selection.Visible, provenance, selection.Suppressed));
            return;
        }

        if (provenance is not null) WriteProvenance(provenance);
        if (format == OutputFormats.Plain)
        {
            foreach (var diagnostic in ScreenplayDiagnostics.Order(selection.Visible)) WriteLine(diagnostic);
            return;
        }

        WriteGrouped(selection.Visible);
    }

    /// <summary>
    /// Serializes provenance and diagnostics for a machine-readable output format.
    /// </summary>
    /// <param name="format">The resolved output format.</param>
    /// <param name="diagnostics">The diagnostics to serialize.</param>
    /// <param name="provenance">Optional source-provider and compatibility provenance.</param>
    /// <param name="suppressed">The number of diagnostics omitted by the output filter.</param>
    /// <returns>The JSON payload.</returns>
    internal static string JsonFor(
        string format,
        IEnumerable<ScreenplayDiagnostic> diagnostics,
        ScreenplayGenerationProvenance? provenance,
        int suppressed = 0)
    {
        var options = string.Equals(format, OutputFormats.Json, StringComparison.Ordinal)
            ? OutputFormatter.IndentedJsonSerializerOptions
            : OutputFormatter.JsonSerializerOptions;

        var payload = new
        {
            Provenance = provenance is null
                ? null
                : new
                {
                    provenance.Provider,
                    provenance.ProviderVersion,
                    Projects = provenance.Projects.Select(project => new
                    {
                        project.Project,
                        project.TargetFramework,
                        project.Packages,
                        project.Assemblies,
                        project.Capabilities,
                        SourcePolicy = project.SourcePolicy is null
                            ? null
                            : new
                            {
                                project.SourcePolicy.LogicalProjectPath,
                                project.SourcePolicy.ProjectIdentity,
                                project.SourcePolicy.PolicyVersion,
                                project.SourcePolicy.DisplayRoot,
                                project.SourcePolicy.CasePolicy
                            },
                        SourceStructure = project.SourceStructure is null
                            ? null
                            : new
                            {
                                project.SourceStructure.ProjectRole,
                                project.SourceStructure.PolicyVersion,
                                project.SourceStructure.FeatureRoot,
                                project.SourceStructure.Module,
                                project.SourceStructure.NamespaceSegmentsToSkip
                            }
                    }),
                    Compatibility = provenance.Compatibility is null
                        ? null
                        : new
                        {
                            SupportTier = provenance.Compatibility.SupportTier.ToString(),
                            RecognitionStatus = provenance.Compatibility.RecognitionStatus.ToString(),
                            SemanticConformance = provenance.Compatibility.SemanticConformance.ToString(),
                            LoweringFidelity = provenance.Compatibility.LoweringFidelity.ToString(),
                            provenance.Compatibility.Explanation
                        }
                },
            Diagnostics = ScreenplayDiagnostics.Order(diagnostics).Select(diagnostic => new
            {
                Severity = LabelFor(diagnostic.Severity),
                diagnostic.Code,
                diagnostic.Message,
                diagnostic.Location,
                diagnostic.Subject,
                diagnostic.Outcome,
                diagnostic.Guidance
            }),
            Suppressed = suppressed > 0 ? (int?)suppressed : null
        };

        return JsonSerializer.Serialize(payload, options);
    }

    internal static bool IsMachineReadable(string format) =>
        string.Equals(format, OutputFormats.Json, StringComparison.Ordinal) ||
        string.Equals(format, OutputFormats.JsonCompact, StringComparison.Ordinal) ||
        string.Equals(format, OutputFormats.JsonQuiet, StringComparison.Ordinal) ||
        string.Equals(format, OutputFormats.Quiet, StringComparison.Ordinal);

    static void WriteGrouped(IEnumerable<ScreenplayDiagnostic> diagnostics)
    {
        foreach (var group in ScreenplayDiagnostics.GroupBySeverity(diagnostics))
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine($"{GroupHeadingFor(group.Key)} ({group.Count()}):");
            foreach (var diagnostic in group)
            {
                var code = string.IsNullOrWhiteSpace(diagnostic.Code) ? string.Empty : $" {diagnostic.Code}";
                var location = string.IsNullOrWhiteSpace(diagnostic.Location) ? string.Empty : $" [{diagnostic.Location}]";
                Console.Error.WriteLine($"  {LabelFor(diagnostic.Severity)}{code}:{location} {diagnostic.Message}");
                foreach (var line in GuidanceLinesFor(diagnostic)) Console.Error.WriteLine(line);
            }
        }
    }

    static void WriteLine(ScreenplayDiagnostic diagnostic)
    {
        Console.Error.WriteLine(LineFor(diagnostic));
        foreach (var line in GuidanceLinesFor(diagnostic)) Console.Error.WriteLine(line);
    }

    static string OneLine(string value) => value.ReplaceLineEndings(" ").Trim();

    static void WriteProvenance(ScreenplayGenerationProvenance provenance)
    {
        Console.Error.WriteLine();
        Console.Error.WriteLine("source compatibility:");
        Console.Error.WriteLine($"  provider: {provenance.Provider} {provenance.ProviderVersion}");
        foreach (var project in provenance.Projects)
        {
            Console.Error.WriteLine($"  project: {project.Project} ({project.TargetFramework ?? "unknown target framework"})");
            Console.Error.WriteLine($"    packages: {Describe(project.Packages.Select(package => $"{package.Id} {package.Version}"))}");
            Console.Error.WriteLine($"    assemblies: {Describe(project.Assemblies.Select(assembly => $"{assembly.Name} {assembly.Version}"))}");
            Console.Error.WriteLine($"    capabilities: {Describe(project.Capabilities)}");
            if (project.SourcePolicy is { } sourcePolicy)
            {
                Console.Error.WriteLine($"    logical project: {sourcePolicy.LogicalProjectPath}");
                Console.Error.WriteLine($"    project identity: {sourcePolicy.ProjectIdentity}");
                Console.Error.WriteLine($"    source policy: version {sourcePolicy.PolicyVersion}, {sourcePolicy.DisplayRoot} display root, {sourcePolicy.CasePolicy} case policy");
            }
            if (project.SourceStructure is { } sourceStructure)
            {
                Console.Error.WriteLine($"    project role: {sourceStructure.ProjectRole}");
                Console.Error.WriteLine($"    source structure: version {sourceStructure.PolicyVersion}, feature root {sourceStructure.FeatureRoot ?? "none"}, module {sourceStructure.Module ?? "none"}, {sourceStructure.NamespaceSegmentsToSkip} namespace segments skipped");
            }
        }

        if (provenance.Compatibility is { } compatibility)
        {
            Console.Error.WriteLine($"  support tier: {compatibility.SupportTier}");
            Console.Error.WriteLine($"  recognition: {compatibility.RecognitionStatus}");
            Console.Error.WriteLine($"  semantic conformance: {compatibility.SemanticConformance}");
            Console.Error.WriteLine($"  lowering fidelity: {compatibility.LoweringFidelity}");
            Console.Error.WriteLine($"  evidence: {compatibility.Explanation}");
        }
    }

    static string Describe(IEnumerable<string> values)
    {
        var materialized = values.ToArray();
        return materialized.Length == 0 ? "none resolved" : string.Join(", ", materialized);
    }
}
