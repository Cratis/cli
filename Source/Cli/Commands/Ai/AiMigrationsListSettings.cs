// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>Options for listing migration profiles.</summary>
public sealed class AiMigrationsListSettings : GlobalSettings
{
    /// <summary>Gets or sets a local checkout of Cratis/AI.</summary>
    [CommandOption("--source <PATH>")]
    [Description("Read the corpus from a local Cratis/AI checkout instead of downloading it. Pins a revision and works offline. Env: CRATIS_AI_SOURCE")]
    public string? Source { get; set; }
}
