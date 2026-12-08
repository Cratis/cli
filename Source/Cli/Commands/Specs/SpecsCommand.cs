// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Screenplay;

namespace Cratis.Cli.Commands.Specs;

/// <summary>
/// Runs a model's Screenplay specifications through the deterministic in-memory reference evaluator.
/// </summary>
[CommandEffect(CommandEffect.ReadOnly)]
[CliCommand("specs", "Run a model's specifications. Exit 0 passed, 1 a specification failed, 2 usage or read refusal, 3 nothing conclusive ran")]
[CliExample("specs")]
[CliExample("specs", "./screenplays")]
[CliExample("specs", "./screenplays", "--filter", "Projects.Registration.Register.RegisteringAProject")]
[CliExample("specs", "./screenplays", "--format", "json")]
[CliExample("specs", "./screenplays", "--verbose")]
[LlmDescription("Runs every specification a Screenplay model declares - slice specifications and the ones a state machine, workflow or graph declares - through the deterministic in-memory reference evaluator, and reports each as passed, failed or unsupported. Read-only: it reads the model, contacts nothing, writes nothing and never executes model-attached code, reporting a result as unsupported with the capability it lacks and the reason instead. A folder is one application; a single .play file is that file and the imports it resolves. The model is opened the way screenplay export and screenplay diff open it, so a folder's persisted .screenplay/identities.json supplies the semantic ids and they match the Screenplay MCP, no catalog is created or repaired, and a catalog that no longer maps the model is refused rather than run with derived ids. The report holds sourceRevision, outcome, discovered, selected, executed, passed, failed, unsupported, diagnostics, planIssues and results; outcome values are lowercase, while executionOutcome and diagnostic severity are PascalCase. An unsupported result is never counted as failed and is left out of executed. Exit 0 every selected specification passed with at least one discovered, 1 at least one failed, 2 usage, an unknown selection or a read refusal, 3 the model does not bind, something is unsupported with nothing failed, or the model declares no specifications. These codes mirror the standalone screenplay test tool rather than the CLI's shared exit codes, so 3 means nothing conclusive ran; the one deliberate difference from that tool is that a model with no specifications is not reported as a pass.")]
[LlmOption("[PATH]", "string", "Existing .play file with its imports, or a model folder. Defaults to the current directory.")]
[LlmOption("--filter", "string", "Exact case-sensitive dotted specification address, or an exact semantic id. A module, feature or slice address matches no specification and is refused rather than treated as a scope. Defaults to every specification.")]
[LlmOption("--verbose", "flag", "Opt in to the evaluator's verbose report by sending verbose: true on every run-specifications page. Refused with exit 2 and an upgrade diagnostic when the embedded Screenplay MCP does not advertise a verbose parameter. Absent, the request and the report are unchanged.")]
[LlmOption("--format", "string", "Case-sensitive text or json; defaults to text even when redirected. json writes one compact line.")]
[LlmOption("-o|--output", "string", "plain reports one line per specification; table keeps full text detail. json/json-compact select JSON. Must agree with --format if both are given.")]
public sealed class SpecsCommand : Command<SpecsSettings>
{
    static readonly JsonSerializerOptions _compact = new() { WriteIndented = false };
    static readonly JsonSerializerOptions _indented = new() { WriteIndented = true };

    /// <inheritdoc/>
    public override int Execute(CommandContext context, SpecsSettings settings, CancellationToken cancellationToken)
    {
        var format = ReportFormat(settings);
        if (format is null || !ScreenplayModelCommandLine.IsValid(context, 1, "--filter", "--format", "--output", "--verbose"))
        {
            return ScreenplayModelCommandLine.Refuse("Usage: cratis specs [PATH] [--filter ADDRESS_OR_ID] [--format text|json] [--verbose]");
        }

        var path = settings.Path ?? Directory.GetCurrentDirectory();
        try
        {
            var run = SpecificationRun.Of(path, settings.Filter, settings.Verbose, new ScreenplayMcpRunner(), cancellationToken);
            if (format == "json") Console.Out.WriteLine(run.Json.ToJsonString(Indented(settings) ? _indented : _compact));
            else SpecificationReportText.Write(run.Report, Console.Out, string.Equals(settings.Output, OutputFormats.Plain, StringComparison.OrdinalIgnoreCase));
            return run.Report.ExitCode;
        }
        catch (Exception exception) when (ScreenplayModelSource.IsReadFailure(exception))
        {
            return ScreenplayModelCommandLine.Refuse(exception.Message);
        }
    }

    static bool Indented(SpecsSettings settings)
    {
        // Only the CLI-generic "-o json" indents; "--format json" writes the standalone tool's single line.
        return string.Equals(settings.Output, "json", StringComparison.OrdinalIgnoreCase);
    }

    static string? ReportFormat(SpecsSettings settings)
    {
        var format = OutputFormat(settings.Output, settings.Format);
        if (format is not ("text" or "json")) return null;
        return settings.Format is null || settings.Format == format ? format : null;
    }

    static string? OutputFormat(string? output, string? format) => output?.ToLowerInvariant() switch
    {
        "plain" or "table" => "text",
        "json" or "json-compact" => "json",
        null => format ?? "text",
        _ => null
    };
}
