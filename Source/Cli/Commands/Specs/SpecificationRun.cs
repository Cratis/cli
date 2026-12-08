// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text;
using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Ai;
using Cratis.Cli.Commands.Screenplay;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Cli.Commands.Specs;

/// <summary>
/// Runs a model's specifications through the Screenplay reference evaluator and reports what it found.
/// </summary>
/// <param name="Json">The report as the standalone tool writes it.</param>
/// <param name="Report">The same report, for the human form and the exit code.</param>
/// <remarks>
/// <para>
/// The run goes through the Screenplay MCP's own run-specifications tool rather than driving the evaluator types in
/// the Cratis.Screenplay.Semantics.Execution namespace directly. Both are public at 7.1.0, and an earlier design
/// chose the types: compile a plan, run each specification, then build the addresses, the selection and the report
/// in this assembly. That turned out to put the parts most likely to drift here. The MCP tool reports the whole
/// contract the CLI has to match - the dotted addresses, the semantic ids, what the filter selects, the counts, the
/// failure detail, the plan issues and the result paging - so reading it keeps one implementation of them, in the
/// library that owns them, and keeps this command's report equal to the standalone tool's by construction rather
/// than by two implementations agreeing. That is why there is no address index, no selection and no report
/// serializer here; the only thing this type decides is the outcome for a model that declares nothing.
/// </para>
/// </remarks>
internal sealed record SpecificationRun(JsonObject Json, SpecificationReport Report)
{
    /// <summary>
    /// The largest page the reference evaluator's result set accepts.
    /// </summary>
    const int Page = 200;

    /// <summary>
    /// The field names the standalone tool reports, in the order it reports them. The diagnostics and results fields
    /// are assembled here; the rest are carried through from the evaluator unchanged.
    /// </summary>
    static readonly string[] _fields =
        ["sourceRevision", "outcome", "discovered", "selected", "executed", "passed", "failed", "unsupported", "diagnostics", "planIssues", "results"];

    internal static SpecificationRun Of(string target, string? filter, CancellationToken cancellationToken) =>
        Of(target, filter, false, new ScreenplayMcpRunner(), cancellationToken);

    internal static SpecificationRun Of(string target, string? filter, bool verbose, IScreenplayMcpRunner runner, CancellationToken cancellationToken)
    {
        var opened = Opened(target);
        var path = Path.GetFullPath(target);
        var root = AiProjectPaths.PhysicalRoot(Directory.Exists(path) ? path : Path.GetDirectoryName(path)!);
        using var session = new ScreenplayMcpSession(runner, root);
        session.Initialize();
        if (verbose && !session.Advertises("run-specifications", "verbose"))
        {
            throw new ScreenplayModelReadRefused(
                "--verbose needs a Screenplay MCP whose run-specifications tool accepts a verbose parameter, and the one embedded in this CLI does not advertise it. Upgrade the CLI to a version that bundles it, or run without --verbose.");
        }

        session.Call("open-workspace", opened);

        var items = new JsonArray();
        JsonElement run;
        string? revision = null;
        var offset = 0;
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            run = session.CallForReport("run-specifications", Selection(filter, offset, revision, verbose));

            // An unbound model reports its diagnostics with no page of results at all.
            if (!run.TryGetProperty("page", out var page) || page.ValueKind != JsonValueKind.Object) break;
            foreach (var item in page.GetProperty("items").EnumerateArray()) items.Add(JsonNode.Parse(item.GetRawText()));
            revision = run.TryGetProperty("sourceRevision", out var source) ? source.GetString() : null;
            offset = page.TryGetProperty("nextOffset", out var next) && next.ValueKind == JsonValueKind.Number ? next.GetInt32() : 0;
        }
        while (offset > 0);

        var json = Reported(run, items);
        Conclude(json);
        return new(json, Read(json));
    }

    static object Opened(string target)
    {
        // The model is opened exactly as export and diff open it, so a folder's persisted identities, a file's
        // imports, the attached bodies and every read refusal are the same ones those commands report. The evaluator
        // then runs that workspace rather than reading the disk a second time.
        //
        // A specification run was meant to be more tolerant than export and diff here, and run with derived ids when
        // the catalog no longer maps the model instead of refusing. There is no read left to do that with: the only
        // derived folder read the CLI has goes through the Screenplay MCP's own open-workspace, and that call refuses
        // the same folder with IdentityMappingConflict. Being tolerant would mean reimplementing the library's disk
        // traversal, exclusions and source limits here, which ScreenplayModelSource.ReadDerivedFolder exists to
        // avoid. So the refusal export and diff give is the refusal this command gives, and the reference page says so.
        var workspace = ScreenplayModelSource.Load(target).Workspace;
        return new { workspaceJson = Encoding.UTF8.GetString(ScreenplayWorkspaceSerializer.Serialize(workspace)) };
    }

    static Dictionary<string, object> Selection(string? filter, int offset, string? revision, bool verbose)
    {
        var selection = new Dictionary<string, object>(StringComparer.Ordinal) { ["offset"] = offset, ["limit"] = Page };
        if (filter is not null) selection["specification"] = filter;
        if (revision is not null) selection["expectedSourceRevision"] = revision;
        if (verbose) selection["verbose"] = true;
        return selection;
    }

    static JsonObject Reported(JsonElement run, JsonArray items)
    {
        // The standalone tool's report is the evaluator's response with its executable diagnostics renamed to
        // diagnostics and its pages flattened into one results array.
        var source = JsonNode.Parse(run.GetRawText())!.AsObject();
        var report = new JsonObject();
        foreach (var field in _fields)
        {
            report[field] = field switch
            {
                "diagnostics" => Taken(source, "executableDiagnostics") ?? new JsonArray(),
                "results" => items,
                _ => Taken(source, field)
            };
        }

        source.Remove("page");

        // Carry anything the evaluator reports that the tool's field list does not name, rather than dropping it.
        foreach (var remaining in source.ToArray())
        {
            source.Remove(remaining.Key);
            report[remaining.Key] = remaining.Value;
        }

        return report;
    }

    static void Conclude(JsonObject json)
    {
        // A model that declares no specification is reported as such rather than as a pass: the evaluator ran nothing,
        // so nothing was proven. This is the one place the report deliberately differs from the standalone tool, which
        // calls an empty selection a pass and exits zero.
        if (json["outcome"]?.GetValue<string>() == SpecificationOutcome.Passed && json["discovered"]?.GetValue<int>() == 0)
        {
            json["outcome"] = SpecificationOutcome.Nothing;
        }
    }

    static JsonNode? Taken(JsonObject source, string field)
    {
        if (!source.TryGetPropertyValue(field, out var value)) return null;
        source.Remove(field);
        return value;
    }

    static SpecificationReport Read(JsonObject json) => new(
        json["sourceRevision"]?.GetValue<string>(),
        json["outcome"]?.GetValue<string>() ?? SpecificationOutcome.Unbound,
        Count(json, "discovered"),
        Count(json, "selected"),
        Count(json, "executed"),
        Count(json, "passed"),
        Count(json, "failed"),
        Count(json, "unsupported"),
        [.. json["diagnostics"]?.AsArray().Select(Diagnostic) ?? []],
        [.. json["results"]?.AsArray().Select(Result) ?? []]);

    static int Count(JsonObject json, string field) => json[field]?.GetValue<int>() ?? 0;

    static SpecificationDiagnostic Diagnostic(JsonNode? node) => new(
        node?["severity"]?.GetValue<string>() ?? string.Empty,
        node?["code"]?.GetValue<string>() ?? string.Empty,
        node?["message"]?.GetValue<string>() ?? string.Empty,
        node?["location"] is JsonObject location
            ? new(location["line"]?.GetValue<int>() ?? 0, location["column"]?.GetValue<int>() ?? 0, location["path"]?.GetValue<string>())
            : null);

    static SpecificationResult Result(JsonNode? node) => new(
        node?["address"]?.GetValue<string>() ?? string.Empty,
        node?["outcome"]?.GetValue<string>() ?? string.Empty,
        [.. node?["failures"]?.AsArray().Select(failure => failure?.GetValue<string>() ?? string.Empty) ?? []],
        node?["capability"]?.GetValue<string>(),
        node?["reason"]?.GetValue<string>());
}
