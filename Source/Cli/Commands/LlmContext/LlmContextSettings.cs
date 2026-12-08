// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.LlmContext;

/// <summary>
/// Settings for the <see cref="LlmContextCommand"/>.
/// </summary>
public class LlmContextSettings : GlobalSettings
{
    /// <summary>
    /// Gets or sets a value indicating whether to output the JSON Schema for the
    /// LLM context descriptor instead of the live descriptor. Useful for AI tools
    /// that want to understand the structure of the output before parsing it.
    /// </summary>
    [CommandOption("--schema")]
    [Description("Output the JSON Schema for the llm-context output format instead of the live descriptor")]
    [DefaultValue(false)]
    public bool Schema { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to print a compact command index.
    /// </summary>
    [CommandOption("--index")]
    [Description("Print a compact index of command groups and root commands instead of the full catalog")]
    [DefaultValue(false)]
    public bool Index { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to print the complete catalog explicitly.
    /// </summary>
    [CommandOption("--full")]
    [Description("Print the complete catalog (the current default); pin this in scripts that need every command")]
    [DefaultValue(false)]
    public bool Full { get; set; }

    /// <summary>
    /// Gets or sets the command group or command path to print.
    /// </summary>
    [CommandOption("--topic <TOPIC>")]
    [Description("Print the catalog for one command group or command, e.g. 'chronicle', 'chronicle observers' or 'init'")]
    public string? Topic { get; set; }
}
