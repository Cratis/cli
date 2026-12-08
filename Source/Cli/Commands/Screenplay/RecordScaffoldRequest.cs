// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// A property of the record being scaffolded.
/// </summary>
/// <param name="Name">The camel-case property name.</param>
/// <param name="Type">A primitive type or the name of a concept already in the model.</param>
internal sealed record RecordScaffoldProperty(string Name, string Type);

/// <summary>
/// What <c language="text">cratis screenplay scaffold records</c> was asked to write.
/// </summary>
/// <param name="Name">The record name.</param>
/// <param name="Properties">The record's properties, in order.</param>
/// <param name="Module">The module that receives the declarations.</param>
/// <param name="Feature">The feature that receives the slices.</param>
/// <param name="Plural">The plural of the record name.</param>
/// <param name="Slices">The slices to write, from <see cref="RecordScaffoldRequest.AllSlices"/>.</param>
/// <param name="Search">The properties the optional search query filters on.</param>
/// <param name="References">The existing records this one points at.</param>
internal sealed partial record RecordScaffoldRequest(
    string Name,
    IReadOnlyList<RecordScaffoldProperty> Properties,
    string Module,
    string Feature,
    string Plural,
    IReadOnlyCollection<string> Slices,
    IReadOnlyList<string> Search,
    IReadOnlyList<string> References)
{
    /// <summary>
    /// The primitive types a property can have.
    /// </summary>
    internal static readonly string[] Primitives = ["String", "Int", "Decimal", "Bool", "Date", "DateTime", "Uuid"];

    /// <summary>
    /// The slices that can be written, in the order they are generated.
    /// </summary>
    internal static readonly string[] AllSlices = ["add", "edit", "remove", "list", "screen"];

    [GeneratedRegex("^[A-Z][A-Za-z0-9]*$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex RecordName { get; }

    [GeneratedRegex("^[a-z][A-Za-z0-9]*$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex PropertyName { get; }

    /// <summary>
    /// Gets the camel-case name of the identifier property each reference adds.
    /// </summary>
    /// <param name="reference">The referenced record.</param>
    /// <returns>The property name, such as <c language="text">roomTypeId</c>.</returns>
    internal static string ReferenceProperty(string reference) => $"{char.ToLowerInvariant(reference[0])}{reference[1..]}Id";

    /// <summary>
    /// Creates a request from the command line, refusing anything the generator cannot write.
    /// </summary>
    /// <param name="settings">The command settings.</param>
    /// <param name="request">The request when the input is valid.</param>
    /// <param name="error">The first thing wrong with the input otherwise.</param>
    /// <returns><see langword="true"/> when the input is valid.</returns>
    internal static bool TryCreate(ScaffoldRecordsSettings settings, out RecordScaffoldRequest request, out string error)
    {
        request = null!;
        var name = settings.Name ?? string.Empty;
        if (!RecordName.IsMatch(name))
        {
            error = $"'{name}' is not a record name: use PascalCase letters and digits, such as Room.";
            return false;
        }

        var properties = new List<RecordScaffoldProperty>();
        foreach (var token in settings.Properties)
        {
            var parts = token.Split(':');
            if (parts.Length != 2 || parts[1].Length == 0 || !PropertyName.IsMatch(parts[0]))
            {
                error = $"'{token}' is not name:Type; the name starts with a lowercase letter, such as capacity:Int.";
                return false;
            }

            if (parts[0].EndsWith('?') || parts[1].EndsWith('?'))
            {
                error = $"'{token}' is optional; optional properties are not scaffolded yet. Add the property by hand afterwards.";
                return false;
            }

            if (string.Equals(parts[0], "id", StringComparison.Ordinal))
            {
                error = "'id' is reserved for the identifier the scaffold generates.";
                return false;
            }

            if (properties.Exists(property => string.Equals(property.Name, parts[0], StringComparison.Ordinal)))
            {
                error = $"Property '{parts[0]}' is listed twice.";
                return false;
            }

            properties.Add(new(parts[0], parts[1]));
        }

        var references = settings.References;
        if (properties.Count == 0)
        {
            error = "At least one property is required, such as name:String.";
            return false;
        }

        foreach (var reference in references)
        {
            var property = ReferenceProperty(reference);
            if (!RecordName.IsMatch(reference) || properties.Exists(existing => string.Equals(existing.Name, property, StringComparison.Ordinal)))
            {
                error = $"'{reference}' is not a record name, or its property '{property}' is already listed.";
                return false;
            }
        }

        var plural = settings.Plural ?? Pluralize(name);
        var slices = SplitList(settings.Slices);
        if (slices.Length == 0) slices = AllSlices;
        var unknownSlice = slices.FirstOrDefault(slice => !AllSlices.Contains(slice, StringComparer.Ordinal));
        if (unknownSlice is not null || !slices.Contains("add", StringComparer.Ordinal) || !slices.Contains("list", StringComparer.Ordinal) || !slices.Contains("screen", StringComparer.Ordinal))
        {
            error = unknownSlice is null
                ? "--slices must include add, list and screen; a command with no screen action has no UI issuer."
                : $"'{unknownSlice}' is not a slice; choose from {string.Join(", ", AllSlices)}.";
            return false;
        }

        var search = SplitList(settings.Search);
        var searchable = properties.Select(property => property.Name).Concat(references.Select(ReferenceProperty)).ToArray();
        var unknownSearch = search.FirstOrDefault(property => !searchable.Contains(property, StringComparer.Ordinal));
        if (unknownSearch is not null)
        {
            error = $"--search names '{unknownSearch}', which is not a property of {name}.";
            return false;
        }

        request = new(name, properties, settings.Module ?? plural, settings.Feature ?? plural, plural, new HashSet<string>(slices, StringComparer.Ordinal), search, references);
        error = string.Empty;
        return true;
    }

    /// <summary>
    /// Gets the plural of a record name with a simple English rule.
    /// </summary>
    /// <param name="name">The record name.</param>
    /// <returns>The plural.</returns>
    internal static string Pluralize(string name)
    {
        if (name.EndsWith('y') && name.Length > 1 && !"aeiou".Contains(char.ToLowerInvariant(name[^2]), StringComparison.Ordinal)) return $"{name[..^1]}ies";
        if (name.EndsWith('s') || name.EndsWith('x') || name.EndsWith("ch", StringComparison.Ordinal) || name.EndsWith("sh", StringComparison.Ordinal)) return $"{name}es";
        return $"{name}s";
    }

    static string[] SplitList(string? list) => (list ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
