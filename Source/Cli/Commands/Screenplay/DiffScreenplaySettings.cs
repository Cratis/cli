// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Settings for the Screenplay diff command.
/// </summary>
public sealed class DiffScreenplaySettings : CommandSettings, IHandlesRemainingArguments
{
    /// <summary>
    /// Gets or sets the before selection.
    /// </summary>
    [CommandArgument(0, "<BEFORE>")]
    [Description("Model folder or .play file before the change.")]
    public string? Before { get; set; }

    /// <summary>
    /// Gets or sets the after selection.
    /// </summary>
    [CommandArgument(1, "<AFTER>")]
    [Description("Model folder or .play file after the change.")]
    public string? After { get; set; }

    /// <summary>
    /// Gets or sets the format selection.
    /// </summary>
    [CommandOption("--format <FORMAT>")]
    [Description("Report format: text (default) or json.")]
    public string? Format { get; set; }

    /// <summary>
    /// Gets or sets the output selection.
    /// </summary>
    [CommandOption("-o|--output <FORMAT>")]
    [Description("CLI report format: plain, table, json or json-compact.")]
    public string? Output { get; set; }
}
