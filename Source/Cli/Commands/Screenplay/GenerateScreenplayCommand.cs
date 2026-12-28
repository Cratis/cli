// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Generates a Cratis Screenplay (<c language="csharp">.play</c>) file from Arc, Marten, or Critter Stack application source — reads
/// the solution or project with Roslyn, hands the compilation to the selected generator, and writes the result.
/// </summary>
[LlmDescription("Generates a Cratis Screenplay (.play) file from Arc, Marten, or Critter Stack SOURCE CODE. Reads a solution or project with Roslyn — it never connects to a running application, so nothing needs to be started first. Writes the .play source to standard output unless --file is given. Diagnostics for anything that could not be expressed go to standard error, grouped by severity; the command exits with a validation error when any of them is an error.")]
[CommandEffect(CommandEffect.Local)]
[CliCommand("generate", "Generate a Screenplay from application source code", Branch = typeof(ScreenplayBranch))]
[CliExample("screenplay", "generate")]
[CliExample("screenplay", "generate", "./MyApp.slnx", "--file", "MyApp.play")]
[CliExample("screenplay", "generate", "./Banking.csproj", "--provider", "marten", "--report-file", "Banking.report.json")]
[CliExample("screenplay", "generate", "./Source/MyApp/MyApp.csproj")]
[CliExample("screenplay", "generate", "--modules-from-namespace-roots", "--skip-segments", "1")]
[LlmOption("[PATH]", "string", "Solution (.slnx, .sln, .slnf), project (.csproj), or folder to read. Defaults to the current directory, searching upwards for a solution or project.")]
[LlmOption("--file", "string", "File to write the generated Screenplay to. Writes to standard output when not given.")]
[LlmOption("--report", "bool", "Write the generation report to standard output instead of the summary. Requires --file and a Marten or Critter Stack source. JSON formats emit canonical bytes. --quiet requires an explicit JSON format with --report.")]
[LlmOption("--report-file", "string", "File to write the canonical JSON generation report to. Supported by Marten and Critter Stack. Must differ from --file.")]
[LlmOption("--provider", "string", "Source framework provider: auto, arc, marten, or critter-stack.")]
[LlmOption("--framework", "string", "Target framework to load from multi-targeted projects. Required when any application project targets several frameworks.")]
[LlmOption("--domain", "string", "Name of the domain the generated document belongs to.")]
[LlmOption("--feature-root", "string", "Project-relative folder beneath which feature and slice placement is derived. Supported by Marten and Critter Stack.")]
[LlmOption("--module", "string", "Name of the module every discovered feature is placed within.")]
[LlmOption("--skip-segments", "int", "Number of leading namespace segments to skip when inferring features and slices.")]
[LlmOption("--modules-from-namespace-roots", "bool", "Name the module of each feature after the outermost segment of its namespace, instead of placing every feature in one module. Combine with --skip-segments when every slice shares a root namespace.")]
[LlmOption("--authoring-only-constructs", "bool", "With Arc, emit constructs not yet executable (operations, routes, reads). The document then has no executable model (PLAY0800); intended for extraction and review. Defaults to false.")]
[LlmOption("--marked-scenario-values", "string", MarkedScenarioValuesOption.Description)]
[LlmOutputAdvice("json-compact", "Without --file, the .play document goes to standard output verbatim. With --file and --report, standard output is the generation report instead of the summary (canonical JSON bytes in JSON formats). json-compact makes the diagnostics machine-readable on standard error.")]
[LlmOption("--min-severity", "string", ScreenplayDiagnosticSettings.SeverityDescription)]
public class GenerateScreenplayCommand : AsyncCommand<GenerateScreenplaySettings>
{
    readonly IScreenplayGeneration _generation;
    readonly Func<Stream> _standardOutput;

    /// <summary>
    /// Initializes a new instance of the <see cref="GenerateScreenplayCommand"/> class.
    /// </summary>
    public GenerateScreenplayCommand()
        : this(ScreenplayGenerations.Create(), Console.OpenStandardOutput)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="GenerateScreenplayCommand"/> class.
    /// </summary>
    /// <param name="generation">The generation to produce the Screenplay with.</param>
    /// <param name="standardOutput">Opens the stream for the document or canonical report bytes on standard output.</param>
    internal GenerateScreenplayCommand(IScreenplayGeneration generation, Func<Stream> standardOutput)
    {
        _generation = generation;
        _standardOutput = standardOutput;
    }

    /// <inheritdoc/>
    public override async Task<int> ExecuteAsync(CommandContext context, GenerateScreenplaySettings settings, CancellationToken cancellationToken)
    {
        var format = settings.ResolveOutputFormat();
        var currentDirectory = Directory.GetCurrentDirectory();

        // Standard output carries the document itself unless a file is given, so failures may not be reported
        // through the ordinary panel — it would end up inside the redirected '.play' file.
        var writesDocumentToStandardOutput = string.IsNullOrWhiteSpace(settings.File);

        var target = ScreenplayTargetResolver.Resolve(settings.Path, currentDirectory);
        if (!target.IsResolved)
        {
            WriteError(format, target.Error!, target.Suggestion, ExitCodes.NotFoundCode);
            return ExitCodes.NotFound;
        }

        var options = settings.ToGenerateOptions();
        var generated = await _generation.Generate(
            target.Path!, options, message => ScreenplayGenerationStage.Write(format, message), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        generated = WithReportDiagnostics(generated, options.IncludeReport);
        using var diagnostics = settings.Diagnostics(format);
        diagnostics.Write(generated.Diagnostics, generated.Provenance);

        var reportPath = await WriteReport(settings.ReportFile, generated, currentDirectory, cancellationToken);
        await WriteReportNotice(reportPath, writesDocumentToStandardOutput, format);

        var exitCode = ScreenplayDiagnostics.ExitCodeFor(generated.Diagnostics);

        // Standard output is the document itself, so a partial one cannot be written there — whatever consumes the
        // redirect would take it for a complete document. A file can, and is: the diagnostics say what is missing.
        if (writesDocumentToStandardOutput)
        {
            if (exitCode != ExitCodes.Success)
            {
                if (!ScreenplayDiagnosticsWriter.IsMachineReadable(format))
                {
                    WriteError(
                        format,
                        ErrorFor(generated),
                        "Pass --file to write the document that was generated anyway, or resolve the reported errors",
                        ExitCodes.ValidationErrorCode);
                }

                return exitCode;
            }

            await using var stream = _standardOutput();
            await ScreenplayDocument.Write(stream, generated.Source, cancellationToken);
            return ExitCodes.Success;
        }

        if (exitCode != ExitCodes.Success && string.IsNullOrEmpty(generated.Source))
        {
            await WriteReportToStandardOutput(settings.Report, format, generated, target.Path!, cancellationToken);
            if (!ScreenplayDiagnosticsWriter.IsMachineReadable(format))
            {
                WriteError(
                    format,
                    ErrorFor(generated),
                    "No document was written because generation produced no source",
                    ExitCodes.ValidationErrorCode);
            }

            return exitCode;
        }

        var outputPath = ScreenplayDocument.ResolvePath(settings.File!, currentDirectory);
        await ScreenplayDocument.WriteToFile(outputPath, generated.Source, cancellationToken);
        await WriteReportToStandardOutput(settings.Report, format, generated, target.Path!, cancellationToken);

        if (exitCode != ExitCodes.Success)
        {
            if (!ScreenplayDiagnosticsWriter.IsMachineReadable(format))
            {
                WriteError(
                    format,
                    ErrorFor(generated),
                    $"The document was still written to {outputPath} — review it, then resolve the reported errors",
                    ExitCodes.ValidationErrorCode);
            }

            return exitCode;
        }

        if (!settings.Report)
        {
            WriteResult(format, (outputPath, reportPath), target.Path!, generated);
        }

        return ExitCodes.Success;
    }

    static GeneratedScreenplay WithReportDiagnostics(GeneratedScreenplay generated, bool requested)
    {
        if (!requested)
        {
            return generated;
        }

        if (generated.Report is { Refusals.IsDefaultOrEmpty: false } report)
        {
            var refusals = report.Refusals.Select(refusal =>
                CritterStackScreenplayGeneration.Map(refusal) with { Severity = ScreenplayDiagnosticSeverity.Error });
            return generated with { Diagnostics = [.. generated.Diagnostics, .. refusals] };
        }

        if (generated.Report is not { CanonicalBytes.IsDefaultOrEmpty: false } &&
            ScreenplayDiagnostics.ExitCodeFor(generated.Diagnostics) == ExitCodes.Success)
        {
            var missing = new ScreenplayDiagnostic(
                ScreenplayDiagnosticSeverity.Error,
                ScreenplayDiagnosticCodes.MissingGenerationReport,
                "The selected provider does not produce a generation report",
                null);
            return generated with { Diagnostics = [.. generated.Diagnostics, missing] };
        }

        return generated;
    }

    static async Task<string?> WriteReport(string? file, GeneratedScreenplay generated, string currentDirectory, CancellationToken cancellationToken)
    {
        if (file is null || generated.Report is not { CanonicalBytes.IsDefaultOrEmpty: false, Refusals.IsDefaultOrEmpty: true } report)
        {
            return null;
        }

        var path = ScreenplayDocument.ResolvePath(file, currentDirectory);
        await ScreenplayDocument.WriteToFile(path, report.CanonicalBytes.AsMemory(), cancellationToken);
        return path;
    }

    static Task WriteReportNotice(string? reportPath, bool writesDocumentToStandardOutput, string format) =>
        reportPath is not null && writesDocumentToStandardOutput && !ScreenplayDiagnosticsWriter.IsMachineReadable(format)
            ? Console.Error.WriteLineAsync($"Report written to {reportPath}")
            : Task.CompletedTask;

    static string ErrorFor(GeneratedScreenplay generated) =>
        $"Screenplay generation reported {generated.Diagnostics.Count(diagnostic => diagnostic.Severity == ScreenplayDiagnosticSeverity.Error)} error(s)";

    static void WriteError(string format, string error, string? suggestion, string errorCode)
    {
        if (GoesToStandardError(format))
        {
            OutputFormatter.WriteError(format, error, suggestion, errorCode);
            return;
        }

        Console.Error.WriteLine();
        Console.Error.WriteLine($"error: {error}");
        if (!string.IsNullOrWhiteSpace(suggestion))
        {
            Console.Error.WriteLine($"  -> {suggestion}");
        }
    }

    /// <summary>
    /// Mirrors the formats <see cref="OutputFormatter.WriteError"/> already reports on standard error.
    /// </summary>
    /// <param name="format">The resolved output format.</param>
    /// <returns><see langword="true"/> when the formatter writes errors to standard error.</returns>
    static bool GoesToStandardError(string format) =>
        string.Equals(format, OutputFormats.Json, StringComparison.Ordinal) ||
        string.Equals(format, OutputFormats.JsonCompact, StringComparison.Ordinal) ||
        string.Equals(format, OutputFormats.Quiet, StringComparison.Ordinal);

    static void WriteResult(string format, (string Play, string? Report) paths, string targetPath, GeneratedScreenplay generated)
    {
        if (string.Equals(format, OutputFormats.Quiet, StringComparison.Ordinal))
        {
            Console.WriteLine(paths.Play);
            return;
        }

        OutputFormatter.WriteObject(
            format,
            new
            {
                Path = paths.Play,
                Source = targetPath,
                generated.Projects,
                Lines = CountLines(generated.Source),
                Diagnostics = generated.Diagnostics.Count,
                paths.Report
            },
            result =>
            {
                var reportLine = result.Report is { } report ? $"\nReport:      {report.EscapeMarkup()}" : string.Empty;

                // Which projects took part is the difference between a document describing the whole application
                // and one describing part of it, so the panel says so rather than only naming what was read.
                var content = new Markup(
                    $"[bold]{result.Path.EscapeMarkup()}[/]\n" +
                    $"Source:      {result.Source.EscapeMarkup()}\n" +
                    $"Projects:    {string.Join(", ", result.Projects).EscapeMarkup()}\n" +
                    $"Lines:       {result.Lines}\n" +
                    $"Diagnostics: {result.Diagnostics}{reportLine}");
                var panel = new Panel(content)
                    .Header(" Screenplay generated ")
                    .Border(BoxBorder.Rounded)
                    .BorderStyle(new Style(OutputFormatter.Success))
                    .Padding(1, 0);

                AnsiConsole.WriteLine();
                AnsiConsole.Write(panel);
                AnsiConsole.MarkupLine($"  [{OutputFormatter.Muted.ToMarkup()}]→ Run it in a local Stage sandbox with: cratis run[/]");
            });
    }

    static int CountLines(string source) =>
        source.Length == 0 ? 0 : source.AsSpan().TrimEnd('\n').Count('\n') + 1;

    async Task WriteReportToStandardOutput(bool requested, string format, GeneratedScreenplay generated, string targetPath, CancellationToken cancellationToken)
    {
        if (!requested || generated.Report is not { CanonicalBytes.IsDefaultOrEmpty: false, Refusals.IsDefaultOrEmpty: true } report)
        {
            return;
        }

        if (ScreenplayDiagnosticsWriter.IsMachineReadable(format))
        {
            await using var stream = _standardOutput();
            await stream.WriteAsync(report.CanonicalBytes.AsMemory(), cancellationToken);
            await stream.FlushAsync(cancellationToken);
            return;
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        foreach (var line in ScreenplayReportWriter.TextFor(report, Path.GetDirectoryName(targetPath)!, home))
        {
            Console.WriteLine(line);
        }
    }
}
