// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Comparison;

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Compares two Screenplay source models.
/// </summary>
[CommandEffect(CommandEffect.ReadOnly)]
[CliCommand("diff", "Compare two models. Exit 0 report emitted, 2 invalid input or comparison refused", Branch = typeof(ScreenplayBranch))]
[CliExample("screenplay", "diff", "./before", "./after", "--format", "json")]
[LlmDescription("Compare two models by persisted identity when both have compatible catalogs, or by address otherwise. Exit 0 even when changed or incomplete, 2 usage or refusal.")]
[LlmOption("<BEFORE>", "string", "Existing .play file or model folder before the change.")]
[LlmOption("<AFTER>", "string", "Existing .play file or model folder after the change.")]
[LlmOption("--format", "string", "Case-sensitive text or json; defaults to text even when redirected.")]
[LlmOption("-o|--output", "string", "plain/table select text; json/json-compact select JSON. Must agree with --format if both are given.")]
public sealed class DiffScreenplayCommand : Command<DiffScreenplaySettings>
{
    /// <inheritdoc/>
    public override int Execute(CommandContext context, DiffScreenplaySettings settings, CancellationToken cancellationToken)
    {
        var format = ReportFormat(settings);
        if (format is null || !ScreenplayModelCommandLine.IsValid(context, "--format", "--output"))
        {
            return ScreenplayModelCommandLine.Refuse("Usage: cratis screenplay diff <before> <after> [--format text|json]");
        }

        try
        {
            var before = Compared(settings.Before!);
            var after = Compared(settings.After!);
            var report = new ScreenplayModelDifference(Side(settings.Before!, before), Side(settings.After!, after), ModelComparison.Compare(before, after));
            if (format == "json") ScreenplayModelDifferenceJson.Write(report, Console.Out, string.Equals(settings.Output, "json-compact", StringComparison.OrdinalIgnoreCase));
            else ScreenplayModelDifferenceText.Write(report, Console.Out);
            return 0;
        }
        catch (Exception exception) when (exception is IncompatibleModelIdentities || ScreenplayModelSource.IsReadFailure(exception))
        {
            return ScreenplayModelCommandLine.Refuse($"Could not compare: {exception.Message}");
        }
    }

    static string? ReportFormat(DiffScreenplaySettings settings)
    {
        if (settings.Before is null || settings.After is null) return null;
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

    static ComparedModel Compared(string path)
    {
        var source = ScreenplayModelSource.Load(path);
        return source.HasPersistedIdentities ? ComparedModel.WithIdentities(source.Workspace) : ComparedModel.WithoutIdentities(source.Workspace);
    }

    static ScreenplayModelDifferenceSide Side(string path, ComparedModel model) => new(
        path,
        model.Workspace.Revision.ToString(),
        model.HasPersistedIdentities,
        model.Workspace.Compilation.Success ? model.Workspace.Compilation.Value?.Model?.Revision.ToString() : null);
}
