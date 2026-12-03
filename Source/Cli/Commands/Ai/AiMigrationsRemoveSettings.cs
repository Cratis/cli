// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>Options for removing migration profiles from the saved AI selection.</summary>
public sealed class AiMigrationsRemoveSettings : AiMigrationSettings
{
    /// <summary>Gets or sets whether to remove every selected migration profile.</summary>
    [CommandOption("--all")]
    [Description("Remove all selected migration profiles. Cannot be combined with IDs.")]
    public bool All { get; set; }
}
