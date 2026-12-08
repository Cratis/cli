// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Cratis.Cli.Commands.Render.Publication;

/// <summary>
/// Describes the observed publication after manifest publication and control-state cleanup succeed.
/// </summary>
/// <param name="Changes">Artifact changes in prepared operation order.</param>
/// <param name="Manifest">The separate ownership manifest boundary.</param>
internal sealed record ArtifactPublicationReceipt(
    IReadOnlyList<ArtifactPublicationChange> Changes,
    ArtifactPublicationManifestReceipt Manifest)
{
    /// <summary>
    /// Gets selected authored addresses and kinds, omitted for an application render.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<RenderScope>? Scope { get; init; }

    /// <summary>
    /// Gets slice addresses outside the selection, omitted for an application render.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? OutsideScope { get; init; }

    /// <summary>
    /// Gets preserved paths with unresolved historical sources, omitted for an application render.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Orphaned { get; init; }

    /// <summary>
    /// Gets edited scaffold files kept as they are, omitted when none was kept.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ArtifactPublicationVerdict>? Kept { get; init; }

    /// <summary>
    /// Gets the customization locations the publication left untouched, omitted when none exists.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Untouched { get; init; }

    /// <summary>
    /// Gets the receipt wire schema version.
    /// </summary>
    public string SchemaVersion => "2";

    /// <summary>
    /// Gets the changed paths grouped by semantic declaration.
    /// </summary>
    public IReadOnlyList<ArtifactSourcePaths> BySource => ArtifactSourcePaths.Group(Changes.Select(change => (change.Path, change.Sources)));

    /// <summary>
    /// Gets the successful filesystem publication status, not a Git commit status.
    /// </summary>
    public string Status => "published";
}
