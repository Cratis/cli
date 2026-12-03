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
[LlmDescription("Runs the specifications a Screenplay model declares through the deterministic in-memory reference evaluator - slice, state-machine, workflow and graph specifications alike. Read-only: it reads the model, contacts nothing, writes nothing and never executes model-attached code, reporting a result as unsupported with its capability and reason instead. A folder is one application; a single .play file is that file and its imports. A folder's persisted .screenplay/identities.json supplies the semantic ids, so they match the Screenplay MCP; unlike screenplay export and screenplay diff, a run never refuses because identity state is stale. Exit 0 every selected specification passed, 1 at least one failed, 2 usage, an unknown selection or a read refusal, 3 the model does not bind, something is unsupported with nothing failed, or the model declares no specifications. These codes mirror the standalone screenplay test tool rather than the CLI's shared exit codes; the one deliberate difference is that a model with no specifications is not reported as a pass.")]
[LlmOption("[PATH]", "string", "Existing .play file with its imports, or a model folder. Defaults to the current directory.")]
[LlmOption("--filter", "string", "Exact case-sensitive dotted specification address, or an exact semantic id. A module, feature or slice address selects nothing and is refused. Defaults to every specification.")]
[LlmOption("--format", "string", "Case-sensitive text or json; defaults to text even when redirected. json writes one compact line.")]
[LlmOption("-o|--output", "string", "plain/table select text; json/json-compact select JSON. Must agree with --format if both are given.")]
public sealed class SpecsCommand : Command<SpecsSettings>
{
    static readonly JsonSerializerOptions _compact = new() { WriteIndented = false };
    static readonly JsonSerializerOptions _indented = new() { WriteIndented = true };

    /// <inheritdoc/>
    public override int Execute(CommandContext context, SpecsSettings settings, CancellationToken cancellationToken)
    {
        var format = ReportFormat(settings);
        if (format is null || !ScreenplayModelCommandLine.IsValid(context, 1, "--filter", "--format", "--output"))
        {
            return ScreenplayModelCommandLine.Refuse("Usage: cratis specs [PATH] [--filter ADDRESS_OR_ID] [--format text|json]");
        }

        var path = settings.Path ?? Directory.GetCurrentDirectory();
        try
        {
            var run = SpecificationRun.Of(path, settings.Filter, cancellationToken);
            if (format == "json") Console.Out.WriteLine(run.Json.ToJsonString(Indented(settings) ? _indented : _compact));
            else SpecificationReportText.Write(run.Report, Console.Out);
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
