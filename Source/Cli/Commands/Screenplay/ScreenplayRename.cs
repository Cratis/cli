// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Ai;

namespace Cratis.Cli.Commands.Screenplay;

internal static class ScreenplayRename
{
    internal static ScreenplayRenameOutcome Run(string folder, RenameScreenplaySettings request, IScreenplayMcpRunner runner)
    {
        var path = AiProjectPaths.PhysicalRoot(folder);
        using var session = new ScreenplayMcpSession(runner, path);
        session.Initialize();
        var workspace = session.Call("open-workspace", new { path });
        var expectedRevision = workspace.GetProperty("revision").GetString();
        var expectedCatalogRevision = workspace.GetProperty("catalogRevision").GetString();
        var matches = ScreenplayRenameTargets.Find(ReadNodes(session, expectedRevision), request.Address!, request.Kind);
        if (matches.Length != 1)
        {
            var reason = matches.Length == 0
                ? $"'{request.Address}' does not name a declaration{(request.Kind is null ? string.Empty : $" of kind {request.Kind}")}."
                : $"'{request.Address}' is ambiguous: {string.Join(", ", matches.Select(ScreenplayRenameTargets.Kind))}. Pass --kind.";
            return new(2, reason, null, null);
        }

        var match = matches[0];
        var arguments = new
        {
            expectedRevision,
            expectedCatalogRevision,
            target = match.GetProperty("handle"),
            expectedName = match.GetProperty("name").GetString(),
            newName = request.NewName
        };
        var proposal = session.Call("propose-rename", arguments, allowAuthoringRefusal: true);
        if (!proposal.GetProperty("success").GetBoolean()) return new(1, proposal.GetRawText(), null, null);
        var proposalId = RequiredProposalId(proposal);
        var applied = session.Call("apply", new { expectedRevision, expectedCatalogRevision, proposalId });
        if (!applied.GetProperty("success").GetBoolean()) throw new ScreenplayModelReadRefused(applied.GetRawText());
        var revision = applied.GetProperty("workspace").GetProperty("catalogRevision").GetString();
        return new(0, null, match.GetProperty("semanticId").GetString(), revision);
    }

    static string RequiredProposalId(JsonElement proposal) =>
        proposal.TryGetProperty("proposalId", out var id) && id.ValueKind == JsonValueKind.String && id.GetString() is { Length: > 0 } value
            ? value
            : throw new ScreenplayModelReadRefused("The rename protocol did not return a proposal ID.");

    static IEnumerable<JsonElement> ReadNodes(ScreenplayMcpSession session, string? expectedRevision)
    {
        var offset = 0;
        do
        {
            var response = session.Call("read-ast", new { expectedRevision, offset });
            var page = response.GetProperty("page");
            if (page.GetProperty("revision").GetString() != expectedRevision)
            {
                throw new ScreenplayModelReadRefused("The AST page does not match the opened workspace revision.");
            }

            foreach (var node in page.GetProperty("items").EnumerateArray()) yield return node;
            var next = page.GetProperty("nextOffset");
            offset = next.ValueKind == JsonValueKind.Number ? next.GetInt32() : 0;
        }
        while (offset > 0);
    }
}
