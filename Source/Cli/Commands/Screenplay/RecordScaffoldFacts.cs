// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// The parts of a model that decide what a scaffold may write and how, read before anything is proposed.
/// </summary>
/// <param name="ReadsProtected">Whether commands read the state they change, which makes edit and remove refuse unknown identifiers.</param>
/// <param name="Concepts">The concepts of the model, keyed by name, each with the primitive it wraps; an empty value marks a concept the scaffold cannot sample.</param>
/// <param name="Names">The declared names of the model, by kind.</param>
/// <param name="References">The records a new record may point at, keyed by name.</param>
internal sealed record RecordScaffoldFacts(
    bool ReadsProtected,
    IReadOnlyDictionary<string, string> Concepts,
    IReadOnlyDictionary<string, IReadOnlySet<string>> Names,
    IReadOnlyDictionary<string, RecordScaffoldReference> References)
{
    /// <summary>
    /// Gets facts for a folder with no model yet.
    /// </summary>
    internal static RecordScaffoldFacts Empty { get; } = new(
        true,
        new Dictionary<string, string>(StringComparer.Ordinal),
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal),
        new Dictionary<string, RecordScaffoldReference>(StringComparer.Ordinal));
}

/// <summary>
/// An existing record that a new record can choose from.
/// </summary>
/// <param name="Concept">The concept of the record's identifier.</param>
/// <param name="Query">The list query that returns the record.</param>
/// <param name="Show">The read model property that names a row in a picker.</param>
internal sealed record RecordScaffoldReference(string Concept, string Query, string Show);
