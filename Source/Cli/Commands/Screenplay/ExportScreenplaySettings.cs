// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Settings for the Screenplay export command.
/// </summary>
public sealed class ExportScreenplaySettings : CommandSettings, IHandlesRemainingArguments
{
    /// <summary>
    /// Gets or sets the path selection.
    /// </summary>
    [CommandArgument(0, "[PATH]")]
    [Description("Existing .play file or model folder. Defaults to the current directory.")]
    public string? Path { get; set; }

    /// <summary>
    /// Gets or sets the scope selection.
    /// </summary>
    [CommandOption("--scope <ADDRESS>")]
    [Description("Scope address: Module[[.Feature...]][[.Slice]].")]
    public string? Scope { get; set; }

    /// <summary>
    /// Gets or sets the output selection.
    /// </summary>
    [CommandOption("-o|--output <PATH>")]
    [Description("Destination file. Omit to emit raw UTF-8 JSON on stdout.")]
    public string? Output { get; set; }
}
