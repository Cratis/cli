// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Settings for the Screenplay rename command.
/// </summary>
public sealed class RenameScreenplaySettings : GlobalSettings, IHandlesRemainingArguments
{
    /// <summary>
    /// Gets or sets the address selection.
    /// </summary>
    [CommandArgument(0, "<ADDRESS>")]
    [Description("Dotted declaration address: Module[[.Feature...]][[.Slice]][[.Declaration]].")]
    public string? Address { get; set; }

    /// <summary>
    /// Gets or sets the newname selection.
    /// </summary>
    [CommandArgument(1, "<NEW-NAME>")]
    [Description("New declaration name.")]
    public string? NewName { get; set; }

    /// <summary>
    /// Gets or sets the folder selection.
    /// </summary>
    [CommandArgument(2, "[FOLDER]")]
    [Description("Model folder. Defaults to the current directory.")]
    public string? Folder { get; set; }

    /// <summary>
    /// Gets or sets the kind selection.
    /// </summary>
    [CommandOption("--kind <KIND>")]
    [Description("Case-insensitive declaration kind, to disambiguate the address.")]
    public string? Kind { get; set; }
}
