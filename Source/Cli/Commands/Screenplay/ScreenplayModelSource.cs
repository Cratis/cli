// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text;
using Cratis.Cli.Commands.Ai;
using Cratis.Screenplay;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Cli.Commands.Screenplay;

internal sealed record ScreenplayModelSource(ScreenplayWorkspace Workspace, bool HasPersistedIdentities)
{
    const string PersistedIdentitiesRequired = "PersistedIdentitiesRequired";

    internal static ScreenplayModelSource Load(string target)
    {
        var path = Path.GetFullPath(target);
        if (Directory.Exists(path))
        {
            var root = AiProjectPaths.PhysicalRoot(path);
            var persisted = OpenPersisted(root, forReleaseBaselineCheck: false);
            return persisted is null ? new(ReadDerivedFolder(root), false) : new(persisted, true);
        }

        if (!File.Exists(path) || !path.EndsWith(".play", StringComparison.OrdinalIgnoreCase))
        {
            throw new ScreenplayModelReadRefused($"'{target}' must be an existing .play file or directory.");
        }

        var parent = AiProjectPaths.PhysicalRoot(Path.GetDirectoryName(path)!);
        var file = new FileInfo(Path.Combine(parent, Path.GetFileName(path)));
        if (file.LinkTarget is not null)
        {
            throw new ScreenplayModelReadRefused($"Refusing symbolic link '{target}'.");
        }
        return new(ReadFile(file.FullName), false);
    }

    internal static ScreenplayWorkspace? OpenPersisted(string path, bool forReleaseBaselineCheck)
    {
        var root = AiProjectPaths.PhysicalRoot(path);
        var opened = forReleaseBaselineCheck ? ScreenplayModelRoot.OpenForReleaseBaselineCheck(root) : ScreenplayModelRoot.Open(root);
        if (opened.Success) return opened.Workspace;
        if (opened.FailureKind == PersistedIdentitiesRequired) return null;
        throw new ScreenplayModelReadRefused(opened.Reason, opened.FailureKind);
    }

    internal static bool IsReadFailure(Exception exception) => exception is ScreenplayModelReadRefused or AiMcpConfigurationInvalid or
        IOException or UnauthorizedAccessException or InvalidWorkspaceDocument or InvalidScreenplayWorkspace or InvalidSemanticContract or
        InvalidPortablePlayPath or ArgumentException or NotSupportedException or JsonException;

    static ScreenplayWorkspace ReadDerivedFolder(string root)
    {
        // The disk workspace's traversal, exclusions, exact bytes and source limits are internal to 7.1.0.
        // Read its public MCP transport instead of approximating those admission rules with a recursive scan.
        using var session = new ScreenplayMcpSession(new ScreenplayMcpRunner(), root);
        session.Initialize();
        var opened = session.Call("open-workspace", new { path = root });
        var expectedRevision = opened.GetProperty("revision").GetString();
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

        var workspace = ScreenplayWorkspaceSerializer.Deserialize(bytes.ToArray());

        // Do not label a catalog installed between the public root open and MCP's snapshot as derived.
        if (OpenPersisted(root, forReleaseBaselineCheck: false) is not null)
        {
            throw new ScreenplayModelReadRefused("Identity state appeared while opening the model. Open it again.");
        }

        var attachments = Attachments(root, workspace.Documents);
        return workspace.WithAttachmentContents(attachments.Contents, attachments.Diagnostics);
    }

    static ScreenplayWorkspace ReadFile(string path)
    {
        var sources = new PlayFileCompiler().CompileApplication(path).Sources;
        var directory = Path.GetDirectoryName(path)!;
        var root = directory;
        while (sources.Any(source => Path.GetRelativePath(root, source.File.Path).StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
        {
            root = Path.GetDirectoryName(root)!;
        }

        var prefix = Relative(root, directory);
        var parser = new ScreenplayCompiler();
        var documents = sources.Select(source =>
        {
            var portable = PortablePlayPath.Parse(NormalizeExtension(Relative(root, source.File.Path)));
            var text = AdaptImports(parser, source, prefix);

            // The compiler resolved the exact source set above. Do not reopen files and accidentally
            // mix different snapshots if the selected source is edited while being loaded.
            var bytes = Encoding.UTF8.GetBytes(text);
            return WorkspaceDocument.Create(ModelRootDocumentKeys.For(portable), portable, bytes);
        }).ToImmutableArray();
        var name = new DirectoryInfo(root).Name;
        var identity = ApplicationIdentity.Create(name);
        var attachments = Attachments(root, documents);
        return ScreenplayWorkspace.Create(identity, name, documents, SemanticIdentityCatalog.Empty(identity), attachments.Contents, attachments.Diagnostics);
    }

    static string AdaptImports(ScreenplayCompiler parser, PlayFileSource source, string prefix)
    {
        var lines = source.Source.Split('\n');
        foreach (var import in ImportSyntax(parser, source))
        {
            var adapted = NormalizeExtension(import.Pattern);
            if (prefix != "." && import.Pattern.StartsWith('/')) adapted = $"/{prefix}/{adapted.TrimStart('/')}";
            if (adapted == import.Pattern) continue;
            var index = import.Location.Line - 1;
            lines[index] = lines[index].Replace($"\"{import.Pattern}\"", $"\"{adapted}\"", StringComparison.Ordinal);
        }

        return string.Join('\n', lines);
    }

    static IEnumerable<FileImportSyntax> ImportSyntax(ScreenplayCompiler compiler, PlayFileSource source)
    {
        // The public parser exposes the authored nodes, not the internal import scanner. A fragment can be
        // written as a whole document or as the body of either a module or a feature.
        PlayPlacement[] placements = [PlayPlacement.Document, new(["ImportModule"]), new(["ImportModule", "ImportFeature"])];
        var parsed = placements.Select(placement => compiler.Parse(source.Source, source.File.RelativePath, placement).Value);
        return parsed.OfType<ApplicationSyntax>().SelectMany(application => application.FileImports.Concat(
            application.Modules.SelectMany(module => module.FileImports.Concat(Imports(module.Features)))))
            .DistinctBy(import => import.Location);
    }

    static IEnumerable<FileImportSyntax> Imports(IEnumerable<FeatureSyntax> features) =>
        features.SelectMany(feature => feature.FileImports.Concat(Imports(feature.Features)));

    static string Relative(string root, string path) => Path.GetRelativePath(root, path).Replace('\\', '/');

    static string NormalizeExtension(string path) => path.EndsWith(".play", StringComparison.OrdinalIgnoreCase) ? $"{path[..^5]}.play" : path;

    static AttachmentFileResult Attachments(string root, ImmutableArray<WorkspaceDocument> documents)
    {
        ImmutableArray<SemanticSourceDocument> sources = [.. documents.Select(document =>
            SemanticSourceDocument.Create(document.Id, document.StableKey, document.Path.Value, document.Text))];
        var attached = AttachmentFiles.Load(root, sources);
        return attached with { Diagnostics = [.. attached.Diagnostics, .. ScreenVisualFiles.Check(root, sources)] };
    }
}
