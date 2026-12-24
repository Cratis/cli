// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using Cratis.Cli.Commands.Screenplay;
using Cratis.Scene.Screenplay.Forward;
using Cratis.Screenplay;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Workspaces;
using Cratis.Stage.Contracts.Rendering;
using Cratis.Stage.Contracts.Scene;
using Cratis.Stage.Contracts.Semantics;
using Cratis.Stage.Rendering.Cratis;
using Cratis.Stage.Rendering.Cratis.Scaffolding;

namespace Cratis.Cli.Commands.Render;

/// <summary>
/// Compiles one Screenplay document set and plans all target artifacts before publication.
/// </summary>
/// <param name="compiler">The semantic document-set compiler.</param>
/// <param name="targets">The static reviewed renderer-target roster.</param>
/// <param name="convertScene">The Scene converter, defaulting to the conversion the bundled Stage serves.</param>
internal sealed partial class ScreenplayPlanning(
    ISemanticModelCompiler compiler,
    RenderTargetRoster targets,
    Func<ApplicationSyntax, SceneApplication>? convertScene = null) : IScreenplayPlanning
{
    readonly Func<ApplicationSyntax, SceneApplication> _convertScene = convertScene ?? StageSceneConversion.Visit;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScreenplayPlanning"/> class with the shipped compiler and targets.
    /// </summary>
    public ScreenplayPlanning()
        : this(new SemanticModelCompiler(), new RenderTargetRoster())
    {
    }

    /// <inheritdoc/>
    public async Task<ScreenplayRenderPlan> Plan(ScreenplayRenderRequest request, CancellationToken cancellationToken)
    {
        var files = Files(request.SourcePath);
        if (files.Count == 0)
        {
            return new(0, [], null);
        }

        if (!targets.TryGet(request.Target, out _))
        {
            return new(files.Count, [Error("CLI-RENDER-001", $"Renderer target '{request.Target}' is not bundled with this CLI.", null)], null);
        }

        var root = File.Exists(request.SourcePath) ? Path.GetDirectoryName(Path.GetFullPath(request.SourcePath))! : request.SourcePath;
        if (File.Exists(Path.Combine(root, ".screenplay", "identities.json")))
        {
            return PlanModelRoot(root, files.Count, request, cancellationToken);
        }

        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create(request.ApplicationName));
        var documents = new List<SemanticSourceDocument>();
        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relativePath = Path.GetRelativePath(root, file).Replace('\\', '/');
            var source = await File.ReadAllTextAsync(file, cancellationToken);

            // A legacy file has no persisted document identity. Bootstrap an opaque key from its
            // portable relative path; never pass directory separators to the non-path key contract.
            var key = $"file-{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(relativePath.Normalize(NormalizationForm.FormC))))}";
            documents.Add(SemanticSourceDocument.Create(
                catalog.ResolveDocument(key),
                key,
                relativePath,
                source));
        }

        var attachments = AttachmentFiles.Load(root, [.. documents]);
        var documentRequest = new ScreenplayDocumentRenderRequest(
            SemanticDocumentSet.Create([.. documents], catalog, attachments.Contents),
            request.ApplicationName,
            request.Target,
            request.ProjectName,
            request.RootNamespace)
        {
            Destination = request.Destination,
            Strict = request.Strict,
            RepositoryRoot = request.RepositoryRoot,
            UpgradeProfile = request.UpgradeProfile,
            Scope = request.Scope,
            MigrateReducers = request.MigrateReducers,
            AttachmentDiagnostics = attachments.Diagnostics,
            ApprovedPackages = request.ApprovedPackages,
            OriginContracts = request.OriginContracts,
            ReleaseBaseline = request.ReleaseBaseline ?? new UnpersistedModelRootReleaseBaseline(root),
            FileHeader = request.FileHeader,
            Strings = RenderStringsCatalog.Read(root),
            ModelRoot = Path.GetFullPath(root)
        };
        return PlanDocuments(documentRequest, cancellationToken);
    }

    /// <inheritdoc/>
    public ScreenplayRenderPlan PlanDocuments(ScreenplayDocumentRenderRequest request, CancellationToken cancellationToken) =>
        PlanDocuments(request, null, null, cancellationToken);

    internal ScreenplayRenderPlan PlanDocuments(ScreenplayDocumentRenderRequest request, ScreenplayWorkspace? workspace, ReleaseBaselineRead? baseline, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var count = request.Documents.Documents.Length;
        if (!targets.TryGet(request.Target, out _))
        {
            return new(count, [Error("CLI-RENDER-001", $"Renderer target '{request.Target}' is not bundled with this CLI.", null)], null);
        }

        var compilation = workspace?.Compilation is { Success: true } saved
            ? new AdmissibleCompilationResult(saved, [])
            : SemanticCompilationSupport.Compile(compiler, request.ApplicationName, request.Documents, request.Strict);
        return PlanCompiled(request, compilation.Compilation, workspace, baseline, cancellationToken, compilation.Exclusions);
    }

    internal ScreenplayRenderPlan PlanCompiled(
        ScreenplayDocumentRenderRequest request,
        CompilationResult<SemanticCompilation> compilation,
        ScreenplayWorkspace? workspace,
        ReleaseBaselineRead? baseline,
        CancellationToken cancellationToken,
        ImmutableArray<SemanticExclusion> exclusions = default)
    {
        try
        {
            return PlanTarget(request, compilation, workspace, baseline, cancellationToken, exclusions);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new RenderFailedUnexpectedly("planning", exception);
        }
    }

    internal ScreenplayRenderPlan PlanTarget(
        ScreenplayDocumentRenderRequest request,
        CompilationResult<SemanticCompilation> compilation,
        ScreenplayWorkspace? workspace,
        ReleaseBaselineRead? baseline,
        CancellationToken cancellationToken,
        ImmutableArray<SemanticExclusion> exclusions = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var count = request.Documents.Documents.Length;
        if (!targets.TryGet(request.Target, out var target))
        {
            return new(count, [Error("CLI-RENDER-001", $"Renderer target '{request.Target}' is not bundled with this CLI.", null)], null);
        }

        var diagnostics = CompilationDiagnostics(request, compilation, workspace, target!);
        if (!compilation.Success)
        {
            return new(count, diagnostics, null);
        }

        var addresses = SemanticAddressIndex.From(compilation.Value!.Model.Application, request.Scope.Length > 0);
        var scopes = RenderExclusionDiagnostics.RejectExcludedScopes(request.Scope, exclusions, addresses, diagnostics);
        var selection = RenderSelection.Resolve(scopes, addresses, diagnostics);
        if (diagnostics.Exists(diagnostic => diagnostic.Severity == ScreenplayDiagnosticSeverity.Error))
        {
            return new(count, diagnostics, null);
        }

        var scene = PrepareScene(request, target!, compilation.Value, diagnostics);
        if (diagnostics.Exists(_ => _.Severity == ScreenplayDiagnosticSeverity.Error))
        {
            return new(count, diagnostics, null);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var execution = CompileSelectedExecution(compilation.Value, addresses, selection, request.Strict, diagnostics);
        if (!execution.Success)
        {
            return new(count, diagnostics, null);
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var inputs = ResolveRenderingInputs(request, target!, addresses, diagnostics);
            if (inputs.Error is { } planningError)
            {
                diagnostics.Add(planningError);
                return new(count, diagnostics, null);
            }

            var contents = RenderImplementationBodies.Resolve(request.Documents, compilation.ImplementationRequirements);
            var releaseBaseline = AssessReleaseBaseline(request, compilation.Value, workspace, baseline);
            var selectedExclusions = SelectedExclusions(selection, exclusions, addresses);
            var artifacts = target!.Plan(compilation.Value, execution.Plan!, request.ProjectName, request.RootNamespace, compilation.ImplementationRequirements, contents, compilation.TypedContextDescriptors, request.AttachmentDiagnostics, diagnostics, scene, selection, request.ApprovedPackages, releaseBaseline, inputs.Input, inputs.Migrations, request.FileHeader, request.Strings, request.Strict, request.RepositoryRoot, request.ModelRoot, inputs.ProfileVersion, request.Destination, selectedExclusions, request.OriginContracts);
            cancellationToken.ThrowIfCancellationRequested();
            diagnostics.AddRange(RenderExclusionDiagnostics.Describe(selectedExclusions, addresses.Slices.Count()));
            return RenderedPlan(count, diagnostics, artifacts, compilation.Value, selectedExclusions) with
            {
                SemanticAddresses = addresses,
                Exclusions = exclusions.IsDefault ? [] : exclusions,
                Selection = selection,
                ScaffoldOptions = ScaffoldOptionsOrNull(target, compilation.Value.Model.Application.Name, request, inputs.Input, scene, inputs.ProfileVersion),
                Target = target
            };
        }
        catch (InvalidCratisBackendApplicationScaffold exception)
        {
            diagnostics.Add(Error("CLI-RENDER-002", exception.Message, null));
            return new(count, diagnostics, null);
        }
        catch (InvalidSemanticContract exception)
        {
            diagnostics.Add(Error("CLI-RENDER-005", $"The bundled renderer violated its contract. Nothing was planned or published. Report this to Cratis/Stage with this message: {exception.Message}", null));
            return new(count, diagnostics, null);
        }
        catch (InvalidArtifactRenderContract exception)
        {
            diagnostics.Add(Error("CLI-RENDER-005", exception.Message, null));
            return new(count, diagnostics, null);
        }
    }

    static List<ScreenplayDiagnostic> CompilationDiagnostics(ScreenplayDocumentRenderRequest request, CompilationResult<SemanticCompilation> compilation, ScreenplayWorkspace? workspace, IRenderTarget target)
    {
        var diagnostics = compilation.Diagnostics.Select(Map).Concat(RepositoryRootDiagnostics(request, target)).ToList();
        if (workspace is null)
        {
            diagnostics.AddRange(request.AttachmentDiagnostics.Select(Map));
        }
        return diagnostics;
    }

    static RenderingInputs ResolveRenderingInputs(ScreenplayDocumentRenderRequest request, IRenderTarget target, SemanticAddressIndex addresses, List<ScreenplayDiagnostic> diagnostics)
    {
        var convention = target.UsesCratisConventions
            ? CratisReducerConvention.Resolve(request.ApplicationName, request.Destination, new(request.ProjectName ?? request.ApplicationName, request.RootNamespace ?? request.ApplicationName))
            : default;
        if (convention.Error is { } conventionError)
        {
            return new(null, [], null, conventionError);
        }
        var profileVersion = ResolveProfileVersion(request, target);
        var migration = ResolveMigration(request, target, addresses, diagnostics);
        return new(convention.Input, migration.Evidence, profileVersion.Version, profileVersion.Error ?? migration.Error);
    }

    static ReleaseBaselineAssessment AssessReleaseBaseline(ScreenplayDocumentRenderRequest request, SemanticCompilation compilation, ScreenplayWorkspace? workspace, ReleaseBaselineRead? baseline) =>
        request.ReleaseBaseline?.Assess(compilation) ??
        (workspace is not null && baseline is { Status: not "absent" }
            ? StageReleaseBaseline.Check(workspace, baseline)
            : ReleaseBaselineAssessment.NotSupplied);

    static ImmutableArray<SemanticExclusion> SelectedExclusions(RenderSelection? selection, ImmutableArray<SemanticExclusion> exclusions, SemanticAddressIndex addresses) =>
        selection?.SelectExclusions(exclusions, addresses) ?? (exclusions.IsDefault ? [] : exclusions);

    static (string? Version, ScreenplayDiagnostic? Error) ResolveProfileVersion(ScreenplayDocumentRenderRequest request, IRenderTarget target)
    {
        if (RenderProfileVersion.UpgradeRefusal(request.UpgradeProfile, target.UsesCratisConventions, request.Scope.Length > 0) is { } refusal)
        {
            return (null, refusal);
        }

        return target.UsesCratisConventions ? RenderProfileVersion.Resolve(request.Destination, request.UpgradeProfile) : default;
    }

    static (IReadOnlyList<ReducerMigrationEvidence> Evidence, ScreenplayDiagnostic? Error) ResolveMigration(
        ScreenplayDocumentRenderRequest request, IRenderTarget target, SemanticAddressIndex addresses, List<ScreenplayDiagnostic> diagnostics)
    {
        if (!target.UsesCratisConventions)
        {
            if (request.MigrateReducers.Length > 0)
            {
                diagnostics.Add(new(ScreenplayDiagnosticSeverity.Warning, "CLI-RENDER-030", $"Renderer target '{request.Target}' ignores --migrate-reducer.", null));
            }
            return ([], null);
        }
        return request.MigrateReducers.Length == 0 || request.Scope.Length == 0
            ? CratisReducerMigration.Resolve(request.MigrateReducers, request.Destination, addresses)
            : ([], Error(CratisReducerMigration.RefusalCode, "--migrate-reducer persists the reducer configuration, so it needs a whole-application render; remove --scope.", null));
    }

    static SemanticExecutionPlanCompilation CompileSelectedExecution(SemanticCompilation compilation, SemanticAddressIndex addresses, RenderSelection? selection, bool strict, List<ScreenplayDiagnostic> diagnostics)
    {
        var selectedSlices = selection is null
            ? []
            : addresses.Slices.Where(slice => selection.Contains(slice.Id.ToString(), addresses)).Select(slice => slice.Id).ToArray();
        var execution = CompileExecution(compilation.Model, addresses, selection is null ? null : selectedSlices, !strict);
        diagnostics.AddRange(execution.Issues.Select(issue => CratisRenderAdmission.Map(
            new ArtifactRenderDiagnostic($"PLAN-{issue.Kind.ToString().ToUpperInvariant()}", ArtifactRenderDiagnosticSeverity.Error, issue.Details, issue.Artifact),
            compilation)));
        diagnostics.AddRange(execution.UnselectedIssues.Select(issue => new ScreenplayDiagnostic(
            ScreenplayDiagnosticSeverity.Warning,
            $"PLAN-{issue.Kind.ToString().ToUpperInvariant()}",
            issue.Details,
            addresses.Resolve(issue.Artifact.ToString()).Address?.Replace('/', '.') ?? issue.Artifact.ToString())));
        return execution;
    }

    static SemanticExecutionPlanCompilation CompileExecution(ExecutableSemanticModel model, SemanticAddressIndex addresses, SemanticId[]? selected, bool degradeUnexecutableSlices)
    {
        var execution = selected is null ? SemanticExecutionPlan.Compile(model) : SemanticExecutionPlan.Compile(model, selected);
        if (execution.Success || !degradeUnexecutableSlices)
        {
            return execution;
        }

        // Renderers only require a plan whose revision matches the model; they do not consume its contents.
        // A slice the plan cannot execute is therefore reported as a warning (an unselected issue) instead of
        // refusing the whole render. Strict mode keeps refusing.
        var owners = execution.Issues.Select(issue => addresses.Owners(issue.Artifact.ToString())).Select(chain => chain.Count > 0 ? chain[^1] : string.Empty).ToArray();
        if (owners.Any(owner => !addresses.Slices.Any(slice => slice.Id.ToString() == owner)))
        {
            return execution;
        }

        var remaining = (selected ?? addresses.Slices.Select(slice => slice.Id)).Where(id => !owners.Contains(id.ToString())).ToArray();
        var degraded = SemanticExecutionPlan.Compile(model, remaining);
        return degraded.Success ? degraded : execution;
    }

    static ScreenplayRenderPlan RenderedPlan(int count, List<ScreenplayDiagnostic> planningDiagnostics, ArtifactRenderPlan artifacts, SemanticCompilation compilation, ImmutableArray<SemanticExclusion> exclusions = default) =>
        new(count, [.. planningDiagnostics, .. RenderExclusionDiagnostics.WithoutDuplicates(artifacts.Diagnostics, exclusions).Select(diagnostic => CratisRenderAdmission.Map(diagnostic, compilation))], artifacts)
        {
            PlanningDiagnostics = [.. planningDiagnostics]
        };

    static CratisPlanOptions? ScaffoldOptionsOrNull(IRenderTarget target, string applicationName, ScreenplayDocumentRenderRequest request, ArtifactRenderInput? renderingInput, SceneApplication? scene, string? profileVersion) =>
        target.UsesCratisConventions ? ScaffoldOptionsFor(PlanOptionsFor(applicationName, request, profileVersion), request, renderingInput, scene) : null;

    static CratisPlanOptions PlanOptionsFor(string applicationName, ScreenplayDocumentRenderRequest request, string? profileVersion) =>
        CratisRenderAdmission.Options(applicationName, request.ProjectName, request.RootNamespace, request.Strict) with { RepositoryRoot = request.RepositoryRoot, ProfileVersion = profileVersion };

    static CratisPlanOptions ScaffoldOptionsFor(CratisPlanOptions options, ScreenplayDocumentRenderRequest request, ArtifactRenderInput? renderingInput, SceneApplication? scene)
    {
        // Origin contracts are left out of the scaffold options on purpose: Stage refuses them in a scaffold-only plan, and a refused
        // scaffold plan counts as having no scaffold files, which would silently disable --keep-scaffold-edits.
        var applicationName = options.ApplicationName;
        var profileVersion = options.ProfileVersion;
        var usesPrimeReact = CratisRenderTarget.UsesPrimeReact(scene);
        var needsProfile = !request.ApprovedPackages.IsEmpty || renderingInput is not null || usesPrimeReact || request.Strings is not null;
        if (!needsProfile)
        {
            return options with { FileHeader = request.FileHeader };
        }

        // A caller profile carries the header itself; Stage refuses the FileHeader option next to one that does.
        var rendering = CratisRenderAdmission.RenderingOptions(applicationName, request.ProjectName, request.RootNamespace, request.FileHeader) with { Strict = request.Strict, RepositoryRoot = request.RepositoryRoot };
        var profile = CratisRendering.CreateProfile(options.ApplicationName, rendering, null, request.Strings?.Files, request.Strings?.DefaultLocale, request.ApprovedPackages, usesPrimeReact, profileVersion);
        return options with { Profile = renderingInput is null ? profile : CratisRendering.WithReducerConvention(profile, renderingInput) };
    }

    static SceneApplication? CompileScene(SemanticDocumentSet documents, List<ScreenplayDiagnostic> diagnostics, SceneApplication? providedScene, Func<ApplicationSyntax, SceneApplication> convertScene)
    {
        var compilation = new PlayFileCompiler(new DocumentSetPlayFiles(documents), new ScreenplayCompiler()).CompileFolder(".");
        diagnostics.AddRange(compilation.Result.Diagnostics.Select(Map));
        if (!compilation.Result.Success)
        {
            return null;
        }

        if (diagnostics.Exists(diagnostic => diagnostic.Severity == ScreenplayDiagnosticSeverity.Error))
        {
            return null;
        }

        if (providedScene is not null)
        {
            return providedScene;
        }

        try
        {
            var scene = convertScene(compilation.Result.Value!);
            return scene.Screens.Count > 0 ? scene : null;
        }
        catch (UnsupportedUiSyntax exception)
        {
            diagnostics.Add(new(ScreenplayDiagnosticSeverity.Error, UnsupportedUiSyntax.DiagnosticCode, exception.Message, exception.Location.ToString()));
            return null;
        }
    }

    static IReadOnlyList<string> Files(string path) => File.Exists(path)
        ? [Path.GetFullPath(path)]
        : [.. Directory.EnumerateFiles(path, $"*{PlayFileTargetResolver.Extension}", SearchOption.AllDirectories)
            .Select(Path.GetFullPath)
            .Order(StringComparer.Ordinal)];

    static ScreenplayDiagnostic Map(Diagnostic diagnostic) =>
        new(
            (ScreenplayDiagnosticSeverity)(int)diagnostic.Severity,
            diagnostic.Code,
            diagnostic.Message,
            $"{diagnostic.Location.Path ?? "Screenplay"}({diagnostic.Location.Line},{diagnostic.Location.Column})");

    static IEnumerable<ScreenplayDiagnostic> RepositoryRootDiagnostics(ScreenplayDocumentRenderRequest request, IRenderTarget target) =>
        request.RepositoryRoot && !target.UsesCratisConventions
            ? [Error("CLI-RENDER-032", "The selected target does not support --repository-root; use the 'cratis' target.", null)]
            : [];

    static ScreenplayDiagnostic Error(string code, string message, string? location) =>
        new(ScreenplayDiagnosticSeverity.Error, code, message, location);

    SceneApplication? PrepareScene(ScreenplayDocumentRenderRequest request, IRenderTarget target, SemanticCompilation compilation, List<ScreenplayDiagnostic> diagnostics)
    {
        var scene = target.UsesCratisConventions ? CompileScene(request.Documents, diagnostics, request.Scene, _convertScene) : null;
        if (scene is not null)
        {
            diagnostics.AddRange(SceneProfileResolution.Check(scene, request.ApprovedPackages));
        }
        if (!diagnostics.Exists(diagnostic => diagnostic.Severity == ScreenplayDiagnosticSeverity.Error) &&
            target.CheckSemanticVersion(compilation.Model.SemanticVersion) is { } notAdmitted)
        {
            diagnostics.Add(notAdmitted);
        }
        return scene;
    }

    sealed record RenderingInputs(ArtifactRenderInput? Input, IReadOnlyList<ReducerMigrationEvidence> Migrations, string? ProfileVersion, ScreenplayDiagnostic? Error);
}

sealed class DocumentSetPlayFiles(SemanticDocumentSet documents) : IPlayFiles
{
    readonly Dictionary<string, SemanticSourceDocument> _documents = documents.Documents.ToDictionary(
        document => document.DisplayPath,
        StringComparer.Ordinal);

    public IEnumerable<PlayFile> FindIn(string root)
    {
        // A folder is asked for by an import: its files are reported relative to that folder, as a disk does.
        var folder = Path.GetRelativePath(".", root).Replace('\\', '/');
        var prefix = string.Equals(folder, ".", StringComparison.Ordinal) || folder.Length == 0 ? string.Empty : $"{folder.TrimEnd('/')}/";
        return _documents.Values
            .Where(document => document.DisplayPath.StartsWith(prefix, StringComparison.Ordinal))
            .OrderBy(document => document.DisplayPath, StringComparer.Ordinal)
            .Select(document => new PlayFile(Path.Combine(root, document.DisplayPath[prefix.Length..]), document.DisplayPath[prefix.Length..]));
    }

    public string ReadContent(PlayFile file) => _documents[file.RelativePath].Text;
}
