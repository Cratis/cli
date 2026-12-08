// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay;
using Cratis.Screenplay.Completeness;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Mcp;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Compiles Screenplay documents with the <c language="csharp">Cratis.Screenplay</c> compiler.
/// </summary>
/// <remarks>
/// Diagnostics are translated into the same shape generation reports. A file is the root of an application,
/// including its imports; a folder compiles every document beneath it as one application.
/// </remarks>
public sealed class ScreenplayValidation : IScreenplayValidation
{
    readonly IPlayFileCompiler _playFileCompiler;
    readonly ScreenplayBinding _binding = new();
    readonly string? _applicationName = ScreenplayBinding.ApplicationName;
    readonly bool _forTargetAdmission;
    readonly Func<string, string>? _targetIdentifier;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScreenplayValidation"/> class with the default compilers.
    /// </summary>
    public ScreenplayValidation()
        : this(new PlayFileCompiler(), new ScreenplayCompiler())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ScreenplayValidation"/> class.
    /// </summary>
    /// <param name="playFileCompiler">Compiles an application from a root file or folder.</param>
    /// <param name="compiler">The single-document compiler, retained for constructor compatibility.</param>
#pragma warning disable IDE0290 // Keep the existing constructor signature without capturing the obsolete single-document compiler.
    public ScreenplayValidation(IPlayFileCompiler playFileCompiler, IScreenplayCompiler compiler)
    {
        _playFileCompiler = playFileCompiler;
    }
#pragma warning restore IDE0290

    internal ScreenplayValidation(string? applicationName, Func<string, string>? targetIdentifier = null)
        : this()
    {
        _applicationName = applicationName;
        _forTargetAdmission = true;
        _targetIdentifier = targetIdentifier;
    }

    /// <inheritdoc/>
    public ValidatedScreenplay Validate(string targetPath) => Validate(targetPath, CompletenessChecks.None);

    /// <inheritdoc/>
    public bool TryValidateScoped(string targetPath, string scope, CompletenessChecks checks, out ValidatedScreenplay? validated, out ScopeSelectionError? error)
    {
        validated = null;
        try
        {
            var workspace = OpenFolder(targetPath);
            var resolved = workspace is null
                ? ScopedDiagnostics.TryValidate(targetPath, scope, checks, out var scoped, out error)
                : ScopedDiagnostics.TryValidate(workspace.Documents.ToDictionary(document => document.Path.Value, document => document.Text, StringComparer.Ordinal), scope, checks, out scoped, out error);
            if (!resolved) return false;

            var fileCount = workspace?.Documents.Length ?? CountScopedDocuments(targetPath);
            validated = ScopedResult(fileCount, scoped!, checks);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ScreenplayModelReadRefused)
        {
            error = new(ScopeSelectionErrorKind.UnreadablePath, $"Could not check '{targetPath}': {exception.Message}");
            return false;
        }
    }

    /// <inheritdoc/>
    public ValidatedScreenplay ValidateExecutable(string targetPath) => ValidateExecutable(targetPath, CompletenessChecks.None);

    /// <inheritdoc/>
    public ValidatedScreenplay Validate(string targetPath, CompletenessChecks checks)
    {
        var (compilation, sources) = Compile(targetPath, OpenFolder(targetPath));
        return Validated(compilation, sources, checks);
    }

    /// <inheritdoc/>
    public ValidatedScreenplay ValidateExecutable(string targetPath, CompletenessChecks checks)
    {
        var workspace = OpenFolder(targetPath, _forTargetAdmission);
        var (compilation, sources) = Compile(targetPath, workspace);
        var validated = Validated(compilation, sources, checks);
        if (sources.Length == 0 || !compilation.Result.Success)
        {
            return validated with { Executable = false };
        }

        // Binding compiles the same documents again, so only what it adds beyond the source validation is reported.
        var isFile = File.Exists(targetPath);
        var root = isFile ? Path.GetDirectoryName(targetPath)! : targetPath;
        var requestedName = BindingName(workspace);

        // A generated target identifier is not an explicit request to rename the model.
        var targetName = _targetIdentifier?.Invoke(workspace?.ApplicationName ?? requestedName ??
            (isFile ? Path.GetFileNameWithoutExtension(targetPath) : new DirectoryInfo(root).Name));
        var (executable, diagnostics, bound, attachmentDiagnostics) = _binding.BindCompilation(root, sources, requestedName, workspace, targetName);
        var reported = validated.Diagnostics.ToHashSet();
        return validated with
        {
            Diagnostics = [.. validated.Diagnostics, .. diagnostics.Where(diagnostic => !reported.Contains(diagnostic))],
            Executable = executable,
            BindingCompilation = _forTargetAdmission || workspace is not null ? bound : null,
            AttachmentDiagnostics = _forTargetAdmission ? attachmentDiagnostics : []
        };
    }

    static ValidatedScreenplay ScopedResult(int fileCount, ScopedDiagnosticResult scoped, CompletenessChecks checks)
    {
        var requested = checks.Selected.Count > 0;
        var errors = scoped.WholeApplicationErrorCount;
        return new(fileCount, [.. scoped.Diagnostics.Select(diagnostic => Map(diagnostic.Location.Path, diagnostic))])
        {
            Scoped = scoped,
            Checks = checks,
            CompletenessStatus = (requested, errors == 0) switch
            {
                (false, _) => "not requested",
                (_, true) => "ran",
                _ => "skipped"
            },
            CompletenessNote = requested && errors > 0 ? $"completeness checks skipped: the model has {errors} error(s)" : null
        };
    }

    static ValidatedScreenplay Validated(ApplicationCompilation<ApplicationSyntax> compilation, PlayFileSource[] sources, CompletenessChecks checks)
    {
        var result = compilation.Result;
        var errors = result.Diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        var requested = checks.Selected.Count > 0;
        var findings = ModelCompleteness.Check(result, checks);
        return new(sources.Length, [.. result.Diagnostics.Concat(findings).Select(diagnostic => Map(diagnostic.Location.Path, diagnostic))])
        {
            Applications = sources.Length > 0 && result.Value is { } application ? [application] : [],
            Checks = checks,
            CompletenessStatus = (requested, result.Success) switch
            {
                (false, _) => "not requested",
                (_, true) => "ran",
                _ => "skipped"
            },
            CompletenessNote = requested && !result.Success ? $"completeness checks skipped: the model has {errors} error(s)" : null
        };
    }

    static ScreenplayDiagnostic Map(string? path, Diagnostic diagnostic) =>
        new(
            (ScreenplayDiagnosticSeverity)(int)diagnostic.Severity,
            diagnostic.Code,
            diagnostic.Message,
            path is null ? null : $"{path}({diagnostic.Location.Line},{diagnostic.Location.Column})")
        {
            Guidance = ScreenplayDiagnosticGuidance.Of(diagnostic)
        };

    static int CountScopedDocuments(string targetPath)
    {
        // Resolve imports only to count the same documents as unscoped validation; do not compile again.
        var isFile = File.Exists(targetPath);
        var source = new DocumentDiscovery(isFile ? Path.GetDirectoryName(targetPath)! : targetPath);
        var roots = isFile ? [Path.GetFileName(targetPath)] : source.FilesBeneath(string.Empty);
        return PlayImports.Resolve(roots, source).Documents.Count;
    }

    ScreenplayWorkspace? OpenFolder(string targetPath, bool forTargetAdmission = false)
    {
        if (!Directory.Exists(targetPath)) return null;
        try
        {
            return ScreenplayModelSource.OpenPersisted(targetPath, forTargetAdmission);
        }
        catch (ScreenplayModelReadRefused refusal) when (!forTargetAdmission && refusal.FailureKind == "IdentityReconciliationRequired")
        {
            // A source error can itself prevent reconciliation. Show the source diagnostics without
            // deriving new identities, and still refuse reconciliations of otherwise valid source.
            var retained = ScreenplayModelSource.OpenPersisted(targetPath, forReleaseBaselineCheck: true);
            if (retained is not null && !CompileDocuments(retained).Result.Success) return retained;
            throw;
        }
        catch (Exception exception) when (ScreenplayModelSource.IsReadFailure(exception) && exception is not ScreenplayModelReadRefused)
        {
            throw new ScreenplayModelReadRefused(exception.Message);
        }
    }

    string? BindingName(ScreenplayWorkspace? workspace) => !_forTargetAdmission && workspace is not null ? null : _applicationName;

    (ApplicationCompilation<ApplicationSyntax> Compilation, PlayFileSource[] Sources) Compile(string targetPath, ScreenplayWorkspace? workspace)
    {
        if (workspace is not null)
        {
            var persisted = CompileDocuments(workspace);
            return (persisted, persisted.Sources.ToArray());
        }

        var compilation = File.Exists(targetPath) ? _playFileCompiler.CompileApplication(targetPath) : _playFileCompiler.CompileFolder(targetPath);
        return (compilation, compilation.Sources.ToArray());
    }

    ApplicationCompilation<ApplicationSyntax> CompileDocuments(ScreenplayWorkspace workspace) =>
        _playFileCompiler.CompileFolder(workspace.Documents.Select(document => new PlayFileContent(document.Path.Value, document.Text)));

    sealed class DocumentDiscovery(string root) : IPlayDocumentSource
    {
        /// <inheritdoc/>
        public IEnumerable<string> FilesBeneath(string folder) => new PlayFiles().FindIn(Path.Combine(root, folder))
            .Select(file => folder.Length == 0 ? file.RelativePath : $"{folder}/{file.RelativePath}");

        /// <inheritdoc/>
        public string Read(string path) => File.ReadAllText(Path.Combine(root, path));
    }
}
