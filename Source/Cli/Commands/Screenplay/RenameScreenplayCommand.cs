// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Renames a declaration and its references while preserving its identity.
/// </summary>
[CommandEffect(CommandEffect.Local)]
[CliCommand("rename", "Rename a declaration without changing its identity. Exit 0 applied, 1 proposal refused, 2 invalid input or conflict", Branch = typeof(ScreenplayBranch))]
[CliExample("screenplay", "rename", "Sales.Orders.OrderPlaced", "OrderRecorded", "./plays", "--kind", "EventContract")]
[LlmDescription("Rename a declaration and its bound references through a revision-checked MCP proposal. Exit 0 applied, 1 proposal refused, 2 usage, target selection, conflict or tool failure.")]
[LlmOption("<ADDRESS>", "string", "Case-sensitive Module[.Feature...][.Slice][.Declaration] address.")]
[LlmOption("<NEW-NAME>", "string", "New declaration name.")]
[LlmOption("[FOLDER]", "string", "Existing model folder. Defaults to the current directory; individual files are not accepted.")]
[LlmOption("--kind", "string", "Case-insensitive declaration kind. Required when the address otherwise matches more than one declaration.")]
public sealed class RenameScreenplayCommand : Command<RenameScreenplaySettings>
{
    readonly IScreenplayMcpRunner _runner;

    /// <summary>
    /// Initializes a new instance of the <see cref="RenameScreenplayCommand"/> class.
    /// </summary>
    public RenameScreenplayCommand() : this(new ScreenplayMcpRunner())
    {
    }

    internal RenameScreenplayCommand(IScreenplayMcpRunner runner) => _runner = runner;

    /// <inheritdoc/>
    public override int Execute(CommandContext context, RenameScreenplaySettings settings, CancellationToken cancellationToken)
    {
        if (!HasTarget(settings) || !ScreenplayModelCommandLine.IsValid(context, "--kind", "--output", "--quiet", "--yes", "--debug", "--environment"))
        {
            return ScreenplayModelCommandLine.Refuse("Usage: cratis screenplay rename <address> <new-name> [folder] [--kind KIND]");
        }

        var format = !settings.Quiet && string.Equals(settings.Output, OutputFormats.Auto, StringComparison.Ordinal) ? OutputFormats.Plain : settings.ResolveOutputFormat();
        var result = Rename(settings);
        if (result.Reason is not null)
        {
            OutputFormatter.WriteError(format, result.Reason, errorCode: "CLI-SCREENPLAY-RENAME");
        }
        else
        {
            OutputFormatter.WriteObject(format, new { address = settings.Address, newName = settings.NewName, result.SemanticId, result.CatalogRevision }, summary =>
                Console.WriteLine($"Renamed '{summary.address}' to '{summary.newName}'; semantic identity {summary.SemanticId ?? "unassigned"} kept, catalog revision {summary.CatalogRevision}."));
        }
        return result.ExitCode;
    }

    static bool HasTarget(RenameScreenplaySettings settings) =>
        !string.IsNullOrWhiteSpace(settings.Address) && !string.IsNullOrWhiteSpace(settings.NewName);

    ScreenplayRenameOutcome Rename(RenameScreenplaySettings settings)
    {
        try
        {
            return ScreenplayRename.Run(settings.Folder ?? Directory.GetCurrentDirectory(), settings, _runner);
        }
        catch (Exception exception) when (ScreenplayModelSource.IsReadFailure(exception) || exception is InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return new(2, exception.Message, null, null);
        }
    }
}
