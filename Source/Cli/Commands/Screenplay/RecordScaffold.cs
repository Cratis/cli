// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// One declaration a scaffold writes.
/// </summary>
/// <param name="Kind">The kind of declaration, such as slice or screen.</param>
/// <param name="Address">The dotted address that names it.</param>
internal sealed record ScaffoldedDeclaration(string Kind, string Address);

/// <summary>
/// The text a scaffold writes and the declarations in it.
/// </summary>
/// <param name="Source">The Screenplay source, with Unix line endings.</param>
/// <param name="Declarations">The declarations the source adds.</param>
internal sealed record RecordScaffoldSource(string Source, IReadOnlyList<ScaffoldedDeclaration> Declarations);

/// <summary>
/// Writes the standard slices for a record: add, edit, remove, a list with its projection and queries, and a screen.
/// The text is plain Screenplay with fixed two-space indentation; Screenplay's own authoring transaction validates it
/// and assigns identities, so this only has to produce what the grammar accepts.
/// </summary>
internal static partial class RecordScaffold
{
    const string SampleGuid = "11111111-1111-4111-8111-111111111111";

    static readonly string[] _editAndRemove = ["Edit", "Remove"];

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex WordBoundary { get; }

    /// <summary>
    /// Finds what stops a request from being written against a model.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="facts">The facts of the model.</param>
    /// <returns>The problems; empty when the request can be written.</returns>
    internal static IReadOnlyList<string> Check(RecordScaffoldRequest request, RecordScaffoldFacts facts)
    {
        var problems = new List<string>();
        foreach (var property in request.Properties)
        {
            if (RecordScaffoldRequest.Primitives.Contains(property.Type, StringComparer.Ordinal)) continue;
            if (!facts.Concepts.TryGetValue(property.Type, out var primitive)) problems.Add($"Property '{property.Name}' has type '{property.Type}', which is neither a primitive ({string.Join(", ", RecordScaffoldRequest.Primitives)}) nor a concept in the model.");
            else if (primitive.Length == 0) problems.Add($"Concept '{property.Type}' has validation rules or members the scaffold cannot sample; use its primitive type and add the concept by hand.");
        }

        foreach (var reference in request.References)
        {
            if (!facts.References.ContainsKey(reference)) problems.Add($"Reference '{reference}' needs an existing record with a key, an observable or list query and a read model named {reference}; scaffold it first.");
        }

        foreach (var (kind, name) in DeclaredNames(request))
        {
            if (facts.Names.TryGetValue(kind, out var existing) && existing.Contains(name)) problems.Add($"A {kind} named '{name}' already exists.");
        }

        return problems;
    }

    /// <summary>
    /// Writes the source for a request.
    /// </summary>
    /// <param name="request">The request, already checked.</param>
    /// <param name="facts">The facts of the model.</param>
    /// <param name="newRoot">Whether the source starts a new model and so declares the application-wide defaults.</param>
    /// <returns>The source and the declarations in it.</returns>
    internal static RecordScaffoldSource Build(RecordScaffoldRequest request, RecordScaffoldFacts facts, bool newRoot)
    {
        var writer = new Writer(request, facts);
        return writer.Write(newRoot);
    }

    static IEnumerable<(string Kind, string Name)> DeclaredNames(RecordScaffoldRequest request)
    {
        var name = request.Name;
        yield return ("concept", $"{name}Id");
        yield return ("module", request.Module);
        yield return ("readmodel", name);
        yield return ("query", $"All{request.Plural}");
        yield return ("query", $"{name}ById");
        if (request.Search.Count > 0) yield return ("query", $"Search{request.Plural}");
        foreach (var slice in request.Slices.Where(slice => string.Equals(slice, "add", StringComparison.Ordinal) || string.Equals(slice, "edit", StringComparison.Ordinal) || string.Equals(slice, "remove", StringComparison.Ordinal)))
        {
            var verb = Verb(slice);
            yield return ("slice", $"{verb}{name}");
            yield return ("command", $"{verb}{name}");
            yield return ("event", $"{name}{Past(slice)}");
        }

        yield return ("slice", request.Plural);
        if (request.Slices.Contains("screen")) yield return ("screen", request.Plural);
        if (request.Slices.Contains("edit")) yield return ("form", $"Edit{name}Form");
        if (request.References.Count > 0) yield return ("form", $"Add{name}Form");
    }

    static string Verb(string slice) => slice switch { "add" => "Add", "edit" => "Edit", _ => "Remove" };

    static string Past(string slice) => slice switch { "add" => "Added", "edit" => "Edited", _ => "Removed" };

    static string Words(string name) => WordBoundary.Replace(name, " ").ToLowerInvariant();

    static string Sentence(string name) => Capital(Words(name));

    static string Capital(string text) => text.Length == 0 ? text : $"{char.ToUpperInvariant(text[0])}{text[1..]}";

    sealed class Writer(RecordScaffoldRequest request, RecordScaffoldFacts facts)
    {
        readonly StringBuilder _text = new();
        readonly List<ScaffoldedDeclaration> _declarations = [];
        readonly string _name = request.Name;
        readonly string _plural = request.Plural;

        IReadOnlyList<(string Name, string Type)> Members =>
        [
            .. request.Properties.Select(property => (property.Name, property.Type)),
            .. request.References.Select(reference => (RecordScaffoldRequest.ReferenceProperty(reference), facts.References[reference].Concept))
        ];

        internal RecordScaffoldSource Write(bool newRoot)
        {
            if (newRoot) Line(0, "command reads protected\n");
            Line(0, $"concept {_name}Id : Uuid");
            Declare("concept", $"{_name}Id");
            Line(0, string.Empty);
            Line(0, $"module {request.Module}");
            Declare("module", request.Module);
            if (request.Slices.Contains("edit")) Form("Edit", edit: true);
            if (request.References.Count > 0) Form("Add", edit: false);
            Line(1, $"feature {request.Feature}");
            Declare("feature", $"{request.Module}.{request.Feature}");
            if (request.Slices.Contains("add")) Add();
            if (request.Slices.Contains("edit")) Edit();
            if (request.Slices.Contains("remove")) Remove();
            View();
            return new(_text.ToString(), _declarations);
        }

        void Declare(string kind, string address) => _declarations.Add(new(kind, address));

        void Line(int depth, string text) => _text.Append(' ', depth * 2).Append(text).Append('\n');

        string Address(string slice, string? name = null) => $"{request.Module}.{request.Feature}.{slice}{(name is null ? string.Empty : $".{name}")}";

        void Form(string verb, bool edit)
        {
            Line(1, $"form {verb}{_name}Form for {verb}{_name}");
            Declare("form", $"{request.Module}.{verb}{_name}Form");
            if (edit) Line(2, "populate from item");
            foreach (var reference in request.References)
            {
                var picker = facts.References[reference];
                Line(2, $"field {RecordScaffoldRequest.ReferenceProperty(reference)}");
                Line(3, $"choose from query {picker.Query} show {picker.Show}");
            }
        }

        void Slice(string slice) => Line(2, $"slice {(slice == _plural ? "StateView" : "StateChange")} {slice}");

        void Command(string verb, bool generated, bool withProperties, string past, bool reads)
        {
            var command = $"{verb}{_name}";
            Line(3, $"command {command}");
            Line(4, $"id {_name}Id {(generated ? "generated identifier" : "identifier")}");
            if (withProperties) foreach (var (name, type) in Members) Line(4, $"{name} {type}");
            Line(4, "// Add business rules here");
            if (reads) Line(4, $"reads {_name}");
            Line(4, $"produces {_name}{past}");
            Line(5, "for id");
            if (withProperties) foreach (var (name, _) in Members) Line(5, $"{name} = {name}");
            if (generated) Line(4, "returns id");
            Line(3, $"event {_name}{past}");
            if (withProperties) foreach (var (name, type) in Members) Line(4, $"{name} {type}");
        }

        void Add()
        {
            Slice($"Add{_name}");
            Declare("slice", Address($"Add{_name}"));
            Command("Add", true, true, "Added", false);
            Line(3, $"specification Adds{_name}");
            Line(4, $"when Add{_name}");
            Line(5, $"for \"{SampleGuid}\"");
            foreach (var line in Values(1)) Line(5, line);
            Line(4, $"then {_name}Added");
            Line(5, $"for \"{SampleGuid}\"");
            foreach (var line in Values(1)) Line(5, line);
            Line(4, $"then returns \"{SampleGuid}\"");
        }

        void Edit()
        {
            Slice($"Edit{_name}");
            Declare("slice", Address($"Edit{_name}"));
            Command("Edit", false, true, "Edited", facts.ReadsProtected);
            Line(3, $"specification Edits{_name}");
            Given();
            Line(4, $"when Edit{_name}");
            Line(5, $"id = \"{SampleGuid}\"");
            foreach (var line in Values(2)) Line(5, line);
            Line(4, $"then {_name}Edited");
            Line(5, $"for \"{SampleGuid}\"");
            foreach (var line in Values(2)) Line(5, line);
            if (!facts.ReadsProtected) return;
            Line(3, $"specification RefusesToEditAMissing{_name}");
            Line(4, $"when Edit{_name}");
            Line(5, $"id = \"{SampleGuid}\"");
            foreach (var line in Values(2)) Line(5, line);
            Line(4, "then error");
        }

        void Remove()
        {
            Slice($"Remove{_name}");
            Declare("slice", Address($"Remove{_name}"));
            Command("Remove", false, false, "Removed", facts.ReadsProtected);
            Line(3, $"specification Removes{_name}");
            Given();
            Line(4, $"when Remove{_name}");
            Line(5, $"id = \"{SampleGuid}\"");
            Line(4, $"then {_name}Removed");
            Line(5, $"for \"{SampleGuid}\"");
            if (!facts.ReadsProtected) return;
            Line(3, $"specification RefusesToRemoveAMissing{_name}");
            Line(4, $"when Remove{_name}");
            Line(5, $"id = \"{SampleGuid}\"");
            Line(4, "then error");
        }

        void Given()
        {
            Line(4, $"given {_name}Added");
            Line(5, $"for \"{SampleGuid}\"");
            foreach (var line in Values(1)) Line(5, line);
        }

        void View()
        {
            Slice(_plural);
            Declare("slice", Address(_plural));
            Line(3, $"readmodel {_name}");
            Line(4, $"id {_name}Id key");
            foreach (var (name, type) in Members) Line(4, $"{name} {type}");
            Line(3, $"projection {_name}Projection => {_name}");
            Line(4, $"from {_name}Added");
            Line(5, "id = $eventSourceId");
            foreach (var (name, _) in Members) Line(5, $"{name} = {name}");
            if (request.Slices.Contains("edit"))
            {
                Line(4, $"from {_name}Edited");
                foreach (var (name, _) in Members) Line(5, $"{name} = {name}");
            }

            if (request.Slices.Contains("remove")) Line(4, $"remove with {_name}Removed");
            Line(3, $"query All{_plural} => observable {_name}[]");
            Line(3, $"query {_name}ById => {_name} optional");
            Line(4, $"by id {_name}Id");
            if (request.Search.Count > 0)
            {
                Line(3, $"query Search{_plural} => {_name}[]");
                foreach (var property in request.Search) Line(4, $"filter {property} {Members.First(member => string.Equals(member.Name, property, StringComparison.Ordinal)).Type} optional");
            }

            if (request.Slices.Contains("screen")) Screen();
            Line(3, $"specification Shows{_name}");
            Line(4, $"given {_name}Added");
            Line(5, $"for \"{SampleGuid}\"");
            foreach (var line in Values(1)) Line(5, line);
            Line(4, $"then query {_name}ById");
            Line(5, "arguments");
            Line(6, $"id = \"{SampleGuid}\"");
            Line(5, "result");
            Line(6, $"id = \"{SampleGuid}\"");
            foreach (var line in Values(1)) Line(6, line);
        }

        void Screen()
        {
            Line(3, $"screen {_plural}");
            Declare("screen", Address(_plural, _plural));
            Line(4, $"title \"{Sentence(_plural)}\"");
            Line(4, $"data {_name}[] via query All{_plural}");
            Line(4, $"action Add{_name} for screen");
            Line(5, $"label \"Add {Words(_name)}\"");
            foreach (var slice in _editAndRemove.Where(verb => request.Slices.Contains(verb.ToLowerInvariant(), StringComparer.Ordinal)))
            {
                Line(4, $"action {slice}{_name} for item");
                Line(5, $"label \"{slice} {Words(_name)}\"");
                Line(5, "with id from item.id");
            }

            Line(4, $"table {_name}");
            foreach (var (name, _) in Members) Line(5, $"column {name} label \"{Sentence(name)}\"");
        }

        IEnumerable<string> Values(int variant)
        {
            var index = 0;
            foreach (var (name, type) in Members)
            {
                index++;
                yield return $"{name} = {Sample(name, type, variant, index)}";
            }
        }

        string Sample(string name, string type, int variant, int index)
        {
            var primitive = facts.Concepts.TryGetValue(type, out var wrapped) ? wrapped : type;
            return primitive switch
            {
                "String" => $"\"{Sentence(name)} {variant}\"",
                "Int" => variant.ToString(CultureInfo.InvariantCulture),
                "Decimal" => $"{variant}.5",
                "Bool" => variant % 2 == 1 ? "true" : "false",
                "Date" => $"\"2024-01-{variant:00}\"",
                "DateTime" => $"\"2024-01-{variant:00}T00:00:00Z\"",
                _ => $"\"{SampleGuid.Replace('1', (char)('1' + ((index + variant) % 8)))}\""
            };
        }
    }
}
