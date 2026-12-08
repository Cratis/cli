// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Cli.Commands.Ai;
using Cratis.Screenplay;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Writes scaffolded declarations through Screenplay's own authoring transaction, so identities, revision checks and the write journal are the package's.
/// </summary>
internal static class ScreenplayScaffold
{
    internal static ScreenplayScaffoldOutcome Run(string folder, RecordScaffoldRequest request, string? into, bool dryRun, IScreenplayMcpRunner runner)
    {
        if (!Directory.Exists(folder)) return ScreenplayScaffoldOutcome.Refused(2, $"'{folder}' is not a folder.");
        var path = AiProjectPaths.PhysicalRoot(folder);
        if (File.Exists(Path.Combine(path, ".screenplay", "pending.json")))
        {
            return ScreenplayScaffoldOutcome.Refused(2, "A previous write to this model did not finish. Recover it with the Screenplay MCP recover-workspace tool before scaffolding.");
        }

        // Read the model from the guarded workspace snapshot, so files the workspace excludes (bin/, obj/) never count.
        using var session = new ScreenplayMcpSession(runner, path);
        session.Initialize();
        var workspace = session.Call("open-workspace", new { path });
        var expectedRevision = workspace.GetProperty("revision").GetString();
        var expectedCatalogRevision = workspace.GetProperty("catalogRevision").GetString();
        var documents = ReadDocuments(session, expectedRevision);
        var hasModel = documents.Length > 0;
        var file = into ?? (hasModel ? $"{request.Plural}.play" : "application.play");
        var normalized = file.Replace('\\', '/');
        if (Path.IsPathRooted(file) || !normalized.EndsWith(".play", StringComparison.Ordinal) || normalized.Split('/').Any(segment => string.Equals(segment, "..", StringComparison.Ordinal) || string.Equals(segment, ".", StringComparison.Ordinal) || segment.Length == 0))
        {
            return ScreenplayScaffoldOutcome.Refused(2, $"--into '{file}' must be a .play file inside the model folder.");
        }

        RecordScaffoldFacts facts;
        try
        {
            facts = hasModel ? ReadFacts(documents) : RecordScaffoldFacts.Empty;
        }
        catch (ScreenplayModelReadRefused exception)
        {
            return ScreenplayScaffoldOutcome.Refused(1, exception.Message);
        }

        var problems = RecordScaffold.Check(request, facts);
        if (problems.Count > 0) return ScreenplayScaffoldOutcome.Refused(2, string.Join(' ', problems));
        var scaffold = RecordScaffold.Build(request, facts, !hasModel);
        var target = Path.Combine(path, normalized);
        var exists = File.Exists(target);
        var source = scaffold.Source;
        object document;
        if (exists)
        {
            var existing = File.ReadAllText(target);
            var documentId = FindDocument(session, expectedRevision, normalized);
            source = $"{existing}{(existing.EndsWith('\n') ? string.Empty : "\n")}\n{source}";
            document = new { operation = "replace-document", documentId, source };
        }
        else
        {
            document = new { operation = "create-document", stableKey = Path.GetFileNameWithoutExtension(normalized), path = normalized, source };
        }

        var proposal = session.Call(
            "propose-source",
            new { expectedRevision, expectedCatalogRevision, formatting = "PreserveExactSource", validation = "Authoring", documents = new[] { document } },
            allowAuthoringRefusal: true);
        if (!proposal.TryGetProperty("success", out var success) || success.ValueKind != JsonValueKind.True || !proposal.TryGetProperty("proposalId", out var id) || id.ValueKind != JsonValueKind.String)
        {
            return ScreenplayScaffoldOutcome.Refused(1, proposal.GetRawText());
        }

        var proposalId = id.GetString();
        var review = session.Call("read-proposal", new { proposalId });
        var errors = IntroducedErrors(review);
        if (errors.Length > 0)
        {
            session.Call("discard-proposal", new { proposalId });
            return ScreenplayScaffoldOutcome.Refused(1, $"The scaffold introduces errors: {string.Join("; ", errors)}");
        }

        if (dryRun)
        {
            session.Call("discard-proposal", new { proposalId });
            return new(0, null, normalized, !exists, scaffold.Declarations, null, scaffold.Source);
        }

        var applied = session.Call("apply", new { expectedRevision, expectedCatalogRevision, proposalId });
        if (!applied.GetProperty("success").GetBoolean()) throw new ScreenplayModelReadRefused(applied.GetRawText());
        return new(0, null, normalized, !exists, scaffold.Declarations, applied.GetProperty("workspace").GetProperty("catalogRevision").GetString(), null);
    }

    static ImmutableArray<WorkspaceDocument> ReadDocuments(ScreenplayMcpSession session, string? expectedRevision)
    {
        using var bytes = new MemoryStream();
        var offset = 0;
        do
        {
            var page = session.Call("export-workspace", new { expectedRevision, offset });
            bytes.Write(page.GetProperty("bytesBase64").GetBytesFromBase64());
            var next = page.GetProperty("nextOffset");
            offset = next.ValueKind == JsonValueKind.Number ? next.GetInt32() : 0;
        }
        while (offset > 0);

        return ScreenplayWorkspaceSerializer.Deserialize(bytes.ToArray()).Documents;
    }

    static RecordScaffoldFacts ReadFacts(ImmutableArray<WorkspaceDocument> documents)
    {
        var result = new PlayFileCompiler().CompileFolder(documents.Select(document => new PlayFileContent(document.Path.Value, document.Text))).Result;
        if (!result.Success || result.Value is null)
        {
            var errors = result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Take(3).Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}");
            throw new ScreenplayModelReadRefused($"The model does not compile, so nothing can be added to it. {string.Join(' ', errors)}".Trim());
        }

        var application = result.Value;
        var names = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        void Name(string kind, string name)
        {
            if (!names.TryGetValue(kind, out var set)) names[kind] = set = [with(StringComparer.Ordinal)];
            set.Add(name);
        }

        var concepts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var concept in application.Concepts ?? [])
        {
            Name("concept", concept.Name);
            concepts[concept.Name] = concept.IsEnum || (concept.Validations?.Any() ?? false) ? string.Empty : concept.Type;
        }

        var readModels = new Dictionary<string, ReadModelSyntax>(StringComparer.Ordinal);
        var lists = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var module in application.Modules ?? [])
        {
            Name("module", module.Name);
            foreach (var form in module.Forms ?? []) Name("form", form.Name);
            foreach (var screen in module.Screens ?? []) Name("screen", screen.Name);
            foreach (var feature in module.Features ?? []) Visit(feature);
        }

        foreach (var screen in application.Screens ?? []) Name("screen", screen.Name);
        var references = readModels
            .Where(pair => lists.ContainsKey(pair.Key) && pair.Value.Properties.Any(property => property.IsKey))
            .ToDictionary(
                pair => pair.Key,
                pair => new RecordScaffoldReference(
                    pair.Value.Properties.First(property => property.IsKey).Type.Name,
                    lists[pair.Key],
                    pair.Value.Properties.Where(property => !property.IsKey && string.Equals(property.Type.Name, "String", StringComparison.Ordinal)).Select(property => property.Name).FirstOrDefault() ?? pair.Value.Properties.First(property => property.IsKey).Name),
                StringComparer.Ordinal);
        return new(application.CommandReadMode == CommandReadMode.Protected, concepts, names.ToDictionary(pair => pair.Key, pair => (IReadOnlySet<string>)pair.Value, StringComparer.Ordinal), references);

        void Visit(FeatureSyntax feature)
        {
            foreach (var child in feature.Features ?? []) Visit(child);
            foreach (var screen in feature.Screens ?? []) Name("screen", screen.Name);
            foreach (var slice in feature.Slices ?? [])
            {
                Name("slice", slice.Name);
                foreach (var command in slice.Commands ?? []) Name("command", command.Name);
                foreach (var @event in slice.Events ?? []) Name("event", @event.Name);
                foreach (var readModel in slice.ReadModels ?? [])
                {
                    Name("readmodel", readModel.Name);
                    readModels[readModel.Name] = readModel;
                }

                foreach (var screen in slice.Screens ?? []) Name("screen", screen.Name);
                foreach (var query in slice.Queries ?? [])
                {
                    Name("query", query.Name);
                    if (query.ReturnType.IsCollection && query.By is null) lists.TryAdd(query.ReturnType.Name, query.Name);
                }
            }
        }
    }

    static string FindDocument(ScreenplayMcpSession session, string? expectedRevision, string relative)
    {
        var offset = 0;
        do
        {
            var response = session.Call("read-workspace", new { view = "documents", expectedRevision, offset });
            var page = response.TryGetProperty("page", out var inner) ? inner : response;
            foreach (var item in page.GetProperty("items").EnumerateArray())
            {
                var itemPath = item.TryGetProperty("path", out var value) ? value.GetString() : null;
                if (string.Equals(itemPath?.Replace('\\', '/'), relative, StringComparison.Ordinal) && item.TryGetProperty("documentId", out var documentId)) return documentId.GetString()!;
            }

            offset = page.TryGetProperty("nextOffset", out var next) && next.ValueKind == JsonValueKind.Number ? next.GetInt32() : 0;
        }
        while (offset > 0);
        throw new ScreenplayModelReadRefused($"The workspace does not list '{relative}' as a document.");
    }

    static string[] IntroducedErrors(JsonElement review) =>
        review.TryGetProperty("introducedExecutableErrors", out var errors) && errors.ValueKind == JsonValueKind.Array
            ? [.. errors.EnumerateArray().Select(error => error.ValueKind == JsonValueKind.String ? error.GetString()! : error.GetRawText())]
            : [];
}
