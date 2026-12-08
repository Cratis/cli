// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Cli.Commands.Ai;

namespace Cratis.Cli.Templates;

/// <summary>
/// The outcome of the AI-content sync that finishes every creation.
/// </summary>
/// <param name="Status">One of updated, skipped or failed.</param>
/// <param name="Actions">The actions taken, empty when none.</param>
/// <param name="Detail">Human readable detail — actions taken, the skip reason, or the error.</param>
/// <param name="Outcome">One of installed, using-enclosing-install, using-existing-install, skipped or failed.</param>
/// <param name="InstallRoot">The folder whose install is used, when an existing one is.</param>
/// <param name="MissingProfiles">Profiles the template wants that the used install does not select.</param>
public record CreatedProjectAiUpdateResult(
    string Status,
    IReadOnlyList<string> Actions,
    string Detail,
    string? Outcome = null,
    string? InstallRoot = null,
    IReadOnlyList<string>? MissingProfiles = null);

/// <summary>
/// Finishes a created project: changes into the created folder — the working directory for
/// everything that follows — and synchronizes the project's configured Cratis AI content there,
/// exactly as <c language="csharp">cratis ai update</c> would. Projects without a
/// <c language="csharp">.cratis/ai.json</c> skip gracefully; a failure is reported and never
/// discards the scaffold.
/// </summary>
public static class CreatedProjectAiUpdate
{
    const string ConfigurationPath = ".cratis/ai.json";

    /// <summary>
    /// Runs the finishing step against a created project.
    /// </summary>
    /// <param name="outputRoot">The folder the template was created in.</param>
    /// <returns>The sync outcome.</returns>
    public static CreatedProjectAiUpdateResult Run(string outputRoot) => Run(outputRoot, null, []);

    /// <summary>
    /// Runs the finishing step against a created project, using an install that already exists instead of creating a second one.
    /// </summary>
    /// <param name="outputRoot">The folder the template was created in.</param>
    /// <param name="renderedFiles">The files this run wrote, or <see langword="null"/> when unknown.</param>
    /// <param name="keptExisting">Paths relative to the output root that already existed and were left unchanged.</param>
    /// <param name="replacedFiles">The rendered files that overwrote a file that was already there, or <see langword="null"/> when none is known.</param>
    /// <returns>The sync outcome.</returns>
    public static CreatedProjectAiUpdateResult Run(
        string outputRoot,
        IReadOnlyCollection<string>? renderedFiles,
        IReadOnlyCollection<string> keptExisting,
        IReadOnlyCollection<string>? replacedFiles = null)
    {
        // Everything after creation happens inside the created project.
        Environment.CurrentDirectory = outputRoot;

        if (keptExisting.Contains(ConfigurationPath, StringComparer.Ordinal))
        {
            return new CreatedProjectAiUpdateResult("using-install", [], "using the install at the project root.", "using-existing-install", ".");
        }

        // The rendered file counts as the AI configuration only when its separator-normalized relative path is exactly
        // .cratis/ai.json (ordinal, so a case alias is a different file). Unknown rendered files keep the sync.
        var renderedConfiguration = renderedFiles?.FirstOrDefault(file => IsConfiguration(outputRoot, file));
        var configurationFile = renderedConfiguration ?? Path.Combine(outputRoot, ".cratis", "ai.json");
        var provenNew = renderedConfiguration is not null && replacedFiles?.Contains(renderedConfiguration, StringComparer.Ordinal) != true;
        if (!File.Exists(configurationFile) || (renderedFiles is not null && renderedConfiguration is null))
        {
            return new CreatedProjectAiUpdateResult(
                "skipped",
                [],
                $"no {ConfigurationPath} — the template carries no Cratis AI configuration.");
        }

        var enclosing = FindEnclosingInstall(outputRoot);
        if (enclosing is not null) return UseEnclosing(outputRoot, configurationFile, enclosing, provenNew);

        try
        {
            var configuration = AiCorpusSynchronizer.Status(outputRoot).Configuration;
            using var corpus = AiCorpusSource.Resolve(Environment.GetEnvironmentVariable("CRATIS_AI_SOURCE"));
            var result = AiCorpusSynchronizer.Synchronize(outputRoot, corpus.Path, configuration);
            if (result.Conflicts.Count > 0)
            {
                return new CreatedProjectAiUpdateResult(
                    "conflicts",
                    result.Actions,
                    $"Cratis-managed AI files need attention: {string.Join(", ", result.Conflicts)}. No files were changed.");
            }

            return new CreatedProjectAiUpdateResult(
                "updated",
                result.Actions,
                result.Warnings is { Count: > 0 } warnings
                    ? $"synchronized {result.Actions.Count} Cratis AI file(s). {string.Join(' ', warnings)}"
                    : $"synchronized {result.Actions.Count} Cratis AI file(s).");
        }
        catch (Exception error)
        {
            return new CreatedProjectAiUpdateResult(
                "failed",
                [],
                $"running 'cratis ai update' in the created project failed: {error.Message}");
        }
    }

    static bool IsConfiguration(string outputRoot, string file) =>
        string.Equals(Path.GetRelativePath(outputRoot, file).Replace('\\', '/'), ConfigurationPath, StringComparison.Ordinal);

    static string? FindEnclosingInstall(string outputRoot)
    {
        for (var directory = Directory.GetParent(outputRoot); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, ConfigurationPath))) return directory.FullName;
        }

        return null;
    }

    static CreatedProjectAiUpdateResult UseEnclosing(string outputRoot, string configurationFile, string enclosing, bool provenNew)
    {
        var wanted = ReadSelection(configurationFile);
        var present = ReadSelection(Path.Combine(enclosing, ConfigurationPath));

        // The template's own ai.json would make a later 'cratis ai update' here create a nested copy.
        // Only a file this run created is removed, and never through a link.
        if (provenNew) DeleteCreated(configurationFile);

        var missingProfiles = wanted.Profiles.Except(present.Profiles, StringComparer.Ordinal).ToArray();
        var relative = Path.GetRelativePath(outputRoot, enclosing).Replace('\\', '/');
        var where = string.Equals(relative, "..", StringComparison.Ordinal) ? "the parent folder" : $"'{relative}'";
        var detail = $"using the install in {where}.";
        if (missingProfiles.Length > 0)
        {
            var profiles = string.Join(',', present.Profiles.Union(missingProfiles, StringComparer.Ordinal));
            var harnesses = string.Join(',', present.Harnesses);
            detail += $" The template also wants {string.Join(", ", missingProfiles)}; to add it run in {where}: cratis ai install --profiles {profiles} --harnesses {harnesses}";
        }

        return new CreatedProjectAiUpdateResult("using-install", [], detail, "using-enclosing-install", enclosing, missingProfiles);
    }

    static void DeleteCreated(string configurationFile)
    {
        var folder = new DirectoryInfo(Path.GetDirectoryName(configurationFile)!);
        var file = new FileInfo(configurationFile);
        if (folder.LinkTarget is not null || file.LinkTarget is not null) return;

        file.Delete();
        if (!folder.EnumerateFileSystemInfos().Any()) folder.Delete();
    }

    static (string[] Profiles, string[] Harnesses) ReadSelection(string path)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            return (Names(document.RootElement, "profiles"), Names(document.RootElement, "harnesses"));
        }
        catch (JsonException)
        {
            return ([], []);
        }
    }

    static string[] Names(JsonElement root, string property) =>
        root.TryGetProperty(property, out var values) && values.ValueKind == JsonValueKind.Array
            ? [.. values.EnumerateArray().Where(value => value.ValueKind == JsonValueKind.String).Select(value => value.GetString()!)]
            : [];
}
