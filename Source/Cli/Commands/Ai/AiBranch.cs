// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable RCS1251, SA1502, CA1034 // Marker types: intentionally empty and nested for branch hierarchy

namespace Cratis.Cli.Commands.Ai;

/// <summary>
/// Commands for installing and maintaining the Cratis AI corpus and listing its profiles.
/// </summary>
[CliBranch("ai", "Install, update, inspect, and remove Cratis-managed AI guidance, and list the profiles it offers.")]
public static class AiBranch
{
    /// <summary>
    /// Profiles offered by the Cratis AI corpus.
    /// </summary>
    [CliBranch("profiles", "List the profiles the Cratis AI corpus offers.")]
    public static class Profiles;

    /// <summary>
    /// Temporary guidance for upgrading between Cratis major versions.
    /// </summary>
    [CliBranch("migrations", "Find, add, or remove temporary AI guidance for Cratis upgrades.")]
    public static class Migrations;

    /// <summary>
    /// Local analysis of agent session logs.
    /// </summary>
    [CliBranch("usage", "Analyze local agent session logs: cost, loops, handoffs and human interventions. Local only.")]
    public static class Usage;
}
