// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Render.Publication;

/// <summary>
/// Describes the locations of a rendered Cratis application that hold user customizations and are never published into.
/// </summary>
internal static class CustomizationLocations
{
    /// <summary>The customization directory.</summary>
    public const string Directory = "Customizations/";

    /// <summary>The local settings file.</summary>
    public const string LocalSettings = "appsettings.Development.json";

    /// <summary>
    /// Gets the customization locations that exist at the destination and that no operation touches.
    /// </summary>
    /// <param name="destination">The destination directory.</param>
    /// <param name="target">The render target.</param>
    /// <param name="operations">The prepared operations.</param>
    /// <returns>The untouched locations, directory first.</returns>
    public static IReadOnlyList<string> Untouched(string destination, IRenderTarget target, IEnumerable<ArtifactOperation> operations)
    {
        if (!target.UsesCratisConventions)
        {
            return [];
        }

        var paths = operations.Select(_ => _.Path).ToArray();
        var untouched = new List<string>();
        if (System.IO.Directory.Exists(Path.Combine(destination, Directory.TrimEnd('/'))) &&
            !paths.Any(path => path.StartsWith(Directory, StringComparison.OrdinalIgnoreCase)))
        {
            untouched.Add(Directory);
        }

        if (File.Exists(Path.Combine(destination, LocalSettings)) &&
            !paths.Any(path => string.Equals(path, LocalSettings, StringComparison.OrdinalIgnoreCase)))
        {
            untouched.Add(LocalSettings);
        }

        return untouched;
    }

    /// <summary>
    /// Builds the guidance for a refused edited scaffold file.
    /// </summary>
    /// <param name="modules">The authored module names.</param>
    /// <returns>The guidance text.</returns>
    public static string Guidance(IEnumerable<string> modules)
    {
        var scopes = modules.Where(_ => !string.IsNullOrEmpty(_)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(_ => $"--scope {_}").ToArray();
        var render = scopes.Length == 0
            ? "Render only the model changes with --keep-scaffold-edits."
            : $"Render only the model changes with --keep-scaffold-edits, or with {string.Join(' ', scopes)}.";
        return $"{render} Put frontend behavior in Customizations/index.ts or Customizations/index.tsx, service registrations in Customizations/Program.cs and local settings in appsettings.Development.json; later renders leave them untouched.";
    }
}
