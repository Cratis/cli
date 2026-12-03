// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>A catalog migration profile and whether the project declares a matching package major.</summary>
/// <param name="Id">The profile identifier.</param>
/// <param name="Product">The Cratis product the profile upgrades.</param>
/// <param name="From">The starting major version.</param>
/// <param name="To">The target major version.</param>
/// <param name="Relevant">Whether a matching package was detected at the starting major.</param>
sealed record AiMigrationProfile(string Id, string? Product, int? From, int? To, bool Relevant);
