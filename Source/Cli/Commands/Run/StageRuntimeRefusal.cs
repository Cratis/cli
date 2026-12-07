// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// An artifact the Stage admitted the model without, reported next to a ready status.
/// </summary>
/// <param name="Kind">The kind of artifact, for example command, projection or specification.</param>
/// <param name="Artifact">The artifact reference.</param>
/// <param name="Capability">The capability the Stage lacks for it.</param>
/// <param name="Details">Why it is not executed.</param>
/// <param name="Name">The artifact's display name, when the Stage reports one.</param>
public sealed record StageRuntimeRefusal(string Kind, string Artifact, string Capability, string Details, string? Name = null)
{
    /// <summary>
    /// Gets the name to show for the artifact.
    /// </summary>
    public string DisplayName => Name ?? Artifact;
}
