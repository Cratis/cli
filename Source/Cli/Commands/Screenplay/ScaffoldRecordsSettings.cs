// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Settings for the Screenplay record scaffold command.
/// </summary>
public sealed class ScaffoldRecordsSettings : GlobalSettings, IHandlesRemainingArguments
{
    /// <summary>
    /// Gets or sets the record name.
    /// </summary>
    [CommandArgument(0, "<NAME>")]
    [Description("Record name in PascalCase, such as Room.")]
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the properties.
    /// </summary>
    [CommandArgument(1, "[PROPERTY:TYPE]")]
    [Description("One or more name:Type properties. Types: String, Int, Decimal, Bool, Date, DateTime, Uuid or a concept in the model.")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Spectre.Console.Cli uses arrays for variadic arguments and repeatable options.")]
    public string[] Properties { get; set; } = [];

    /// <summary>
    /// Gets or sets the model folder.
    /// </summary>
    [CommandOption("--folder <DIR>")]
    [Description("Model folder. Defaults to the current directory.")]
    public string? Folder { get; set; }

    /// <summary>
    /// Gets or sets the file the declarations are written to.
    /// </summary>
    [CommandOption("--into <FILE>")]
    [Description("File, relative to the folder, that receives the declarations; appended to when it exists. Defaults to <Plural>.play, or application.play for an empty folder.")]
    public string? Into { get; set; }

    /// <summary>
    /// Gets or sets the module.
    /// </summary>
    [CommandOption("--module <MODULE>")]
    [Description("Module for the new declarations. Defaults to the plural of the record name.")]
    public string? Module { get; set; }

    /// <summary>
    /// Gets or sets the feature.
    /// </summary>
    [CommandOption("--feature <FEATURE>")]
    [Description("Feature for the new slices. Defaults to the plural of the record name.")]
    public string? Feature { get; set; }

    /// <summary>
    /// Gets or sets the plural.
    /// </summary>
    [CommandOption("--plural <PLURAL>")]
    [Description("Plural of the record name. Defaults to a simple English rule.")]
    public string? Plural { get; set; }

    /// <summary>
    /// Gets or sets the slices.
    /// </summary>
    [CommandOption("--slices <LIST>")]
    [Description("Comma-separated subset of add,edit,remove,list,screen. Defaults to all; add, list and screen are required.")]
    public string? Slices { get; set; }

    /// <summary>
    /// Gets or sets the search properties.
    /// </summary>
    [CommandOption("--search <PROPERTIES>")]
    [Description("Comma-separated properties to add an optional equality filter query for.")]
    public string? Search { get; set; }

    /// <summary>
    /// Gets or sets the referenced records.
    /// </summary>
    [CommandOption("--references <RECORD>")]
    [Description("An existing record this one points at; repeat for several. Adds <record>Id with a picker.")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Spectre.Console.Cli uses arrays for variadic arguments and repeatable options.")]
    public string[] References { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether to only preview.
    /// </summary>
    [CommandOption("--dry-run")]
    [Description("Propose and print the source without writing anything.")]
    public bool DryRun { get; set; }
}
