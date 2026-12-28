// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Settings for the screenplay generate command.
/// </summary>
public class GenerateScreenplaySettings : ScreenplaySourceSettings
{
    /// <summary>
    /// Gets or sets the solution, project, or folder to generate from.
    /// </summary>
    [CommandArgument(0, "[PATH]")]
    [Description("Solution (.slnx, .sln, .slnf), project (.csproj), or folder to read. Defaults to the current directory, searching upwards for a solution or project.")]
    public string? Path { get; set; }

    /// <summary>
    /// Gets or sets the file the generated Screenplay is written to.
    /// </summary>
    /// <remarks>
    /// Named <c language="csharp">--file</c> rather than <c language="csharp">-o</c> because <c language="csharp">-o</c> is the global output format flag.
    /// </remarks>
    [CommandOption("--file <FILE>")]
    [Description("File to write the generated Screenplay to. Defaults to Screenplay.play in the current directory — or Screenplay-1.play, Screenplay-2.play, and so on when that already exists.")]
    public string? File { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to write the generation report to standard output.
    /// </summary>
    [CommandOption("--report")]
    [Description("Write the generation report to standard output instead of the summary. Requires --file. Supported by Marten and Critter Stack.")]
    public bool Report { get; set; }

    /// <summary>
    /// Gets or sets the file to receive the canonical JSON generation report.
    /// </summary>
    [CommandOption("--report-file <PATH>")]
    [Description("Write the canonical JSON generation report to a file. Supported by Marten and Critter Stack.")]
    public string? ReportFile { get; set; }

    /// <summary>
    /// Gets or sets how generation handles scenarios that state marked values.
    /// </summary>
    [CommandOption("--marked-scenario-values <POLICY>")]
    [Description(MarkedScenarioValuesOption.Description)]
    public string? MarkedScenarioValues { get; set; }

    /// <inheritdoc/>
    public override ValidationResult Validate()
    {
        var validation = base.Validate();
        if (!validation.Successful)
        {
            return validation;
        }

        var markedValuesValidation = MarkedScenarioValuesOption.Validate(MarkedScenarioValues);
        if (!markedValuesValidation.Successful)
        {
            return markedValuesValidation;
        }

        var reportValidation = Report ? ValidateStandardOutputReport() : null;
        return reportValidation ?? ValidateReportFile(validation);
    }

    internal ScreenplayGenerationOptions ToGenerateOptions() => ToGenerationOptions() with
    {
        IncludeReport = Report || ReportFile is not null,
        MarkedScenarioValues = MarkedScenarioValuesOption.Resolve(MarkedScenarioValues)
    };

    ValidationResult? ValidateStandardOutputReport()
    {
        if (string.IsNullOrWhiteSpace(File))
        {
            return ValidationResult.Error("--report writes to standard output and needs --file for the Screenplay document. Use --report-file to save the report instead.");
        }

        if (ResolveOutputFormat() == OutputFormats.Quiet)
        {
            return ValidationResult.Error("--report cannot be used with quiet output. Use --report-file to save the report instead.");
        }

        return null;
    }

    ValidationResult ValidateReportFile(ValidationResult validation)
    {
        if (ReportFile is null)
        {
            return validation;
        }

        if (string.IsNullOrWhiteSpace(ReportFile))
        {
            return ValidationResult.Error("--report-file requires a path.");
        }

        if (string.IsNullOrWhiteSpace(File))
        {
            return validation;
        }

        var currentDirectory = Directory.GetCurrentDirectory();
        return string.Equals(
            ScreenplayDocument.ResolvePath(File, currentDirectory),
            ScreenplayDocument.ResolvePath(ReportFile, currentDirectory),
            StringComparison.OrdinalIgnoreCase)
            ? ValidationResult.Error("--file and --report-file must resolve to different paths.")
            : validation;
    }
}
