// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Templates;
using Cratis.Templating.Packages;

namespace Cratis.Cli.Commands.New;

/// <summary>
/// Selects the template set <c language="bash">cratis new</c> works from: an explicit <c language="bash">--version</c>,
/// otherwise the set installed under <c language="bash">~/.cratis/templates</c> — downloading the latest on first use.
/// </summary>
public static class NewTemplateSelection
{
    /// <summary>
    /// Selects the template set for a run and tells the user when it was downloaded or a cached set is used.
    /// </summary>
    /// <param name="settings">The command settings.</param>
    /// <returns>The selected set.</returns>
    /// <exception cref="Templating.TemplatePackageAcquisitionError">Thrown when no set is installed or cached and downloading fails.</exception>
    public static Task<TemplateSelection> Select(NewSettings settings) => Select(settings, null);

    /// <summary>
    /// Gets the version to acquire a package at: the set's version for its own packages, the latest for any other.
    /// </summary>
    /// <param name="selection">The selected set.</param>
    /// <param name="packageId">The package to acquire.</param>
    /// <returns>The version constraint.</returns>
    public static string VersionFor(TemplateSelection selection, string packageId) =>
        selection.Origin == TemplateSelectionOrigin.Requested || IncludesPackage(selection, packageId)
            ? selection.Version
            : "*";

    internal static async Task<TemplateSelection> Select(NewSettings settings, TemplateInstaller? installer)
    {
        // A package outside the Cratis set needs nothing installed, even when a version is requested.
        if (!UsesTemplateSet(settings))
        {
            return new(settings.Version ?? "*", [settings.Package!], TemplateSelectionOrigin.Requested);
        }

        if (settings.Version is not null)
        {
            return await SelectRequested(settings, settings.Version, installer);
        }

        var selection = await (installer ?? TemplateInstaller.ForCurrentUser()).EnsureInstalled();
        Report(settings, selection);
        return selection;
    }

    internal static string? PackageProblem(NewSettings settings, TemplateSelection selection, string? packageId)
    {
        if (packageId is null || !UsesTemplateSet(settings))
        {
            return null;
        }
        if (IncludesPackage(selection, packageId))
        {
            return null;
        }

        var requirement = packageId.Equals(TemplateCatalogue.FindLanguage("typescript")?.PackageId, StringComparison.OrdinalIgnoreCase)
            ? $"TypeScript needs a Cratis.Templates release whose catalog includes {packageId}."
            : $"The selected Cratis template set does not list {packageId} in its catalog.";
        return $"{requirement} Run 'cratis update' to update the installed templates."
            + (settings.Version is not null ? " Then retry without --version or pin a release that includes the package." : string.Empty);
    }

    /// <summary>
    /// Decides whether a discovered template belongs to the selected set. Legacy root packages can contain another
    /// language's template even when its package is not in the set.
    /// </summary>
    /// <param name="settings">The command settings.</param>
    /// <param name="selection">The selected set.</param>
    /// <param name="template">The discovered template.</param>
    /// <returns>True when the template may be used.</returns>
    internal static bool IncludesTemplate(NewSettings settings, TemplateSelection selection, DiscoveredTemplate template) =>
        !UsesTemplateSet(settings)
        || !template.Manifest.Tags.TryGetValue("language", out var language)
        || TemplateCatalogue.FindLanguage(language)?.PackageId is not { } packageId
        || IncludesPackage(selection, packageId);

    static Task<TemplateSelection> SelectRequested(NewSettings settings, string version, TemplateInstaller? installer)
    {
        var packageId = settings.Package ?? RequestedLanguagePackage(settings.Language);
        var builtInPackages = TemplateSetCatalog.BuiltIn.Packages;
        if (packageId is null || builtInPackages.Contains(packageId, StringComparer.OrdinalIgnoreCase))
        {
            return Task.FromResult(new TemplateSelection(version, builtInPackages, TemplateSelectionOrigin.Requested));
        }

        return (installer ?? TemplateInstaller.ForCurrentUser()).ResolveRequested(version);
    }

    static string? RequestedLanguagePackage(string? language) =>
        language is null ? null : LanguageSelection.Resolve(language).PackageId;

    static bool UsesTemplateSet(NewSettings settings) =>
        settings.Package is null || TemplateCatalogue.Languages.Any(language =>
            string.Equals(language.PackageId, settings.Package, StringComparison.OrdinalIgnoreCase));

    static bool IncludesPackage(TemplateSelection selection, string packageId) =>
        selection.Packages.Contains(packageId, StringComparer.OrdinalIgnoreCase);

    static void Report(NewSettings settings, TemplateSelection selection)
    {
        if (settings.Format != "table" || selection.Origin == TemplateSelectionOrigin.Installed)
        {
            return;
        }

        var muted = OutputFormatter.Muted.ToMarkup();
        var message = selection.Origin == TemplateSelectionOrigin.Downloaded
            ? $"Installed Cratis templates {selection.Version} into ~/.cratis/templates."
            : $"Using cached Cratis templates {selection.Version}; the latest could not be installed: {selection.Notice}";
        AnsiConsole.MarkupLine($"  [{muted}]{message.EscapeMarkup()}[/]");
    }
}
