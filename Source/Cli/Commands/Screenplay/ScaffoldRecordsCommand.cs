// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Writes the standard slices for a record into a Screenplay model.
/// </summary>
[CommandEffect(CommandEffect.Local)]
[CliCommand("records", "Write the add, edit, remove, list and screen declarations for a record. Exit 0 written, 1 proposal refused, 2 invalid input or conflict", Branch = typeof(ScreenplayBranch.Scaffold))]
[CliExample("screenplay", "scaffold", "records", "Room", "name:String", "capacity:Int")]
[CliExample("screenplay", "scaffold", "records", "Room", "name:String", "--references", "RoomType", "--dry-run")]
[LlmDescription("Write standard Screenplay declarations for one record through a revision-checked authoring proposal: a generated-ID add command, edit and remove commands, a projection with a list and by-id query, an optional search query, a screen with actions and a table, and specifications for each. Business rules are left for the author. Exit 0 written or previewed, 1 proposal refused or model unreadable, 2 usage, collision, missing reference or pending journal.")]
[LlmOption("<NAME>", "string", "Record name in PascalCase.")]
[LlmOption("<PROPERTY:TYPE>", "string", "One or more name:Type properties; types are String, Int, Decimal, Bool, Date, DateTime, Uuid or a concept in the model. Optional properties are not supported.")]
[LlmOption("--folder", "string", "Model folder. Defaults to the current directory.")]
[LlmOption("--into", "string", "File relative to the folder; appended to when it exists. Defaults to <Plural>.play, or application.play for an empty folder.")]
[LlmOption("--module", "string", "Module for the declarations. Must not exist yet. Defaults to the plural.")]
[LlmOption("--feature", "string", "Feature for the slices. Defaults to the plural.")]
[LlmOption("--plural", "string", "Plural of the record name. Defaults to a simple English rule.")]
[LlmOption("--slices", "string", "Subset of add,edit,remove,list,screen. Defaults to all; add, list and screen are required.")]
[LlmOption("--search", "string", "Properties to add an optional equality filter query for.")]
[LlmOption("--references", "string", "An existing record to point at; repeatable.")]
[LlmOption("--dry-run", "boolean", "Propose and print the source; write nothing.")]
public sealed class ScaffoldRecordsCommand : Command<ScaffoldRecordsSettings>
{
    readonly IScreenplayMcpRunner _runner;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScaffoldRecordsCommand"/> class.
    /// </summary>
    public ScaffoldRecordsCommand() : this(new ScreenplayMcpRunner())
    {
    }

    internal ScaffoldRecordsCommand(IScreenplayMcpRunner runner) => _runner = runner;

    /// <inheritdoc/>
    public override int Execute(CommandContext context, ScaffoldRecordsSettings settings, CancellationToken cancellationToken)
    {
        const string usage = "Usage: cratis screenplay scaffold records <name> <property:Type>... [--folder DIR] [--into FILE] [--module M] [--feature F] [--plural P] [--slices LIST] [--search PROPS] [--references RECORD]... [--dry-run]";
        if (!ScreenplayModelCommandLine.IsValid(context, 3, "--folder", "--into", "--module", "--feature", "--plural", "--slices", "--search", "--references", "--dry-run", "--output", "--quiet", "--yes", "--debug", "--environment"))
        {
            return ScreenplayModelCommandLine.Refuse(usage);
        }

        if (!RecordScaffoldRequest.TryCreate(settings, out var request, out var error))
        {
            Console.Error.WriteLine(error);
            return ScreenplayModelCommandLine.Refuse(usage);
        }

        var format = !settings.Quiet && string.Equals(settings.Output, OutputFormats.Auto, StringComparison.Ordinal) ? OutputFormats.Plain : settings.ResolveOutputFormat();
        var outcome = Scaffold(settings, request);
        if (outcome.Reason is not null)
        {
            OutputFormatter.WriteError(format, outcome.Reason, errorCode: "CLI-SCREENPLAY-SCAFFOLD");
            return outcome.ExitCode;
        }

        OutputFormatter.WriteObject(
            format,
            new
            {
                file = outcome.File,
                created = outcome.Created,
                dryRun = settings.DryRun,
                declarations = outcome.Declarations.Select(declaration => new { kind = declaration.Kind, address = declaration.Address }),
                catalogRevision = outcome.CatalogRevision,
                source = outcome.Source
            },
            summary =>
            {
                if (settings.DryRun)
                {
                    Console.Out.Write(outcome.Source);
                    return;
                }

                Console.WriteLine($"Added to {outcome.File}:");
                foreach (var declaration in outcome.Declarations) Console.WriteLine($"  {declaration.Kind} {declaration.Address}");
            });
        return outcome.ExitCode;
    }

    ScreenplayScaffoldOutcome Scaffold(ScaffoldRecordsSettings settings, RecordScaffoldRequest request)
    {
        try
        {
            return ScreenplayScaffold.Run(settings.Folder ?? Directory.GetCurrentDirectory(), request, settings.Into, settings.DryRun, _runner);
        }
        catch (Exception exception) when (ScreenplayModelSource.IsReadFailure(exception) || exception is InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return ScreenplayScaffoldOutcome.Refused(1, exception.Message);
        }
    }
}
