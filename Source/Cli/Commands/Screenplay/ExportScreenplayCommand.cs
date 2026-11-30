// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Serialization;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Exports the executable semantic model as canonical JSON.
/// </summary>
[CommandEffect(CommandEffect.Local)]
[CliCommand("export", "Export the executable semantic model. Exit 0 emitted, 1 unbound, 2 invalid input or refusal", Branch = typeof(ScreenplayBranch))]
[CliExample("screenplay", "export", "./plays", "--scope", "Sales.Orders", "--output", "model.json")]
[LlmDescription("Export canonical executable semantic model JSON. Exit 0 emitted, 1 no executable model, 2 usage, scope, read or write refusal.")]
[LlmOption("[PATH]", "string", "Existing .play file with imports, or a model folder. Defaults to the current directory.")]
[LlmOption("--scope", "string", "Optional Module[.Feature...][.Slice] address. Defaults to the whole model.")]
[LlmOption("-o|--output", "string", "Destination file path, not a format. Defaults to raw JSON on stdout.")]
public sealed class ExportScreenplayCommand : Command<ExportScreenplaySettings>
{
    /// <inheritdoc/>
    public override int Execute(CommandContext context, ExportScreenplaySettings settings, CancellationToken cancellationToken)
    {
        if (!ScreenplayModelCommandLine.IsValid(context, "--scope", "--output"))
        {
            return ScreenplayModelCommandLine.Refuse("Usage: cratis screenplay export [PATH] [--scope ADDRESS] [-o PATH]");
        }

        var path = settings.Path ?? Directory.GetCurrentDirectory();
        try
        {
            var workspace = ScreenplayModelSource.Load(path).Workspace;
            var model = workspace.Compilation.Success ? workspace.Compilation.Value?.Model : null;
            if (model is null) return ReportUnbound(path, workspace);

            if (settings.Scope is not null) model = ExecutableSemanticModelScope.Select(model, settings.Scope);
            Write(SemanticModelSerializer.Serialize(model), settings.Output);
            return 0;
        }
        catch (Exception exception) when (exception is InvalidSemanticModelScope || ScreenplayModelSource.IsReadFailure(exception))
        {
            return ScreenplayModelCommandLine.Refuse($"Could not export '{path}': {exception.Message}");
        }
    }

    static int ReportUnbound(string path, ScreenplayWorkspace workspace)
    {
        var errors = workspace.Compilation.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
        Console.Error.WriteLine($"'{path}' has no executable model: {errors.Length} error(s).");
        foreach (var diagnostic in errors) Console.Error.WriteLine($"  {diagnostic.Code}: {diagnostic.Message}");
        return 1;
    }

    static void Write(byte[] bytes, string? destination)
    {
        if (destination is null)
        {
            using var stdout = Console.OpenStandardOutput();
            stdout.Write(bytes);
        }
        else if (!File.Exists(destination) || !File.ReadAllBytes(destination).AsSpan().SequenceEqual(bytes))
        {
            File.WriteAllBytes(destination, bytes);
        }
    }
}
