// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Templating.FileSystem;

/// <summary>
/// Keeps template sources and includes inside the template. A path is contained when, after normalization and
/// after resolving every symbolic link or junction along it, it is the template root itself or a descendant of it.
/// </summary>
internal static class TemplateRoot
{
    /// <summary>
    /// Resolves a manifest-supplied path against the template root, refusing one that leaves it.
    /// </summary>
    /// <param name="templateRoot">The template root.</param>
    /// <param name="path">A path relative to the template root.</param>
    /// <param name="description">What the path is, used in the error message.</param>
    /// <returns>The normalized full path.</returns>
    /// <exception cref="InvalidTemplateManifest">The path leaves the template root.</exception>
    public static string Resolve(string templateRoot, string path, string description)
    {
        var fullPath = Path.GetFullPath(Path.Combine(Path.GetFullPath(templateRoot), path));
        EnsureContained(templateRoot, fullPath, description);
        return fullPath;
    }

    /// <summary>
    /// Refuses a full path that does not stay inside the template root, following links.
    /// </summary>
    /// <param name="templateRoot">The template root.</param>
    /// <param name="fullPath">The path to check.</param>
    /// <param name="description">What the path is, used in the error message.</param>
    /// <exception cref="InvalidTemplateManifest">The path leaves the template root.</exception>
    public static void EnsureContained(string templateRoot, string fullPath, string description)
    {
        if (!OutputRoot.Contains(templateRoot, fullPath))
        {
            throw new InvalidTemplateManifest($"{description} '{fullPath}' resolves outside the template directory '{templateRoot}'.");
        }
    }
}
