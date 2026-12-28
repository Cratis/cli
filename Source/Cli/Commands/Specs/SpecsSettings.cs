// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Specs;

/// <summary>
/// Settings for the specs command.
/// </summary>
public sealed class SpecsSettings : CommandSettings, IHandlesRemainingArguments
{
    /// <summary>
    /// Gets or sets the model selection.
    /// </summary>
    [CommandArgument(0, "[PATH]")]
    [Description("Root Screenplay (.play) file with its imports, or a model folder. Defaults to the current directory.")]
    public string? Path { get; set; }

    /// <summary>
    /// Gets or sets the specification selection.
    /// </summary>
    [CommandOption("--filter <ADDRESS_OR_ID>")]
    [Description("Run one specification by its exact dotted address or semantic id. Defaults to every specification.")]
    public string? Filter { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the run asks the evaluator for its verbose report.
    /// </summary>
    [CommandOption("--verbose")]
    [Description("Ask the evaluator for its verbose report. Needs a Screenplay MCP that advertises the option; refused otherwise.")]
    public bool Verbose { get; set; }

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
