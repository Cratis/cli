// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Output options for commands that report Screenplay diagnostics.
/// </summary>
public class ScreenplayDiagnosticSettings : GlobalSettings
{
    internal const string SeverityOption = "--min-severity <SEVERITY>";
    internal const string SeverityDescription = "Minimum Screenplay diagnostic severity: error, warning, or information (default). This does not change validation or exit codes.";

    /// <summary>
    /// Gets or sets the minimum severity to report, independently of the command's gate.
    /// </summary>
    [CommandOption(SeverityOption)]
    [Description(SeverityDescription)]
    public string? MinSeverity { get; set; }

    /// <inheritdoc/>
    public override ValidationResult Validate() => ValidateSeverity(MinSeverity);

    internal static ScreenplayDiagnosticOutput Diagnostics(string format, string? severity) =>
        new(format, ParseSeverity(severity) ?? ScreenplayDiagnosticSeverity.Information);

    internal static ValidationResult ValidateSeverity(string? severity) => severity is null || ParseSeverity(severity).HasValue
        ? ValidationResult.Success()
        : ValidationResult.Error("--min-severity must be one of: error, warning, information.");

    internal ScreenplayDiagnosticOutput Diagnostics(string format) => Diagnostics(format, MinSeverity);

    static ScreenplayDiagnosticSeverity? ParseSeverity(string? severity) => severity switch
    {
        "error" => ScreenplayDiagnosticSeverity.Error,
        "warning" => ScreenplayDiagnosticSeverity.Warning,
        "information" => ScreenplayDiagnosticSeverity.Information,
        _ => null
    };
}
