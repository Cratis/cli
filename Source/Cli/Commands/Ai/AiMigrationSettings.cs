// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>Options for adding migration profiles to the saved AI selection.</summary>
public class AiMigrationSettings : AiSettings
{
    /// <summary>Gets or sets the migration profile IDs.</summary>
    [CommandArgument(0, "[ID]")]
    [Description("Migration profile IDs (cratis/migrate/*), separated by spaces. Use 'cratis ai migrations list' to discover them.")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Spectre.Console.Cli uses arrays for repeatable arguments.")]
    public string[] Ids { get; set; } = [];
}
