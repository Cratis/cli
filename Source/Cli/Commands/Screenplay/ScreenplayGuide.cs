// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Screenplay.Files;

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// The Screenplay authoring card embedded in this build of the CLI.
/// </summary>
internal static class ScreenplayGuide
{
    const string ResourceName = "Cratis.Cli.Commands.Screenplay.ScreenplayGuide.md";

    /// <summary>
    /// Gets the version of the Screenplay package this CLI bundles, which the card is checked against.
    /// </summary>
    internal static string ScreenplayVersion
    {
        get
        {
            var assembly = typeof(PlayFileCompiler).Assembly;
            var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            return string.IsNullOrWhiteSpace(informational)
                ? assembly.GetName().Version?.ToString() ?? "unknown"
                : informational.Split('+')[0];
        }
    }

    /// <summary>
    /// Reads the embedded card.
    /// </summary>
    /// <returns>The card text, with Unix line endings.</returns>
    internal static string Read()
    {
        using var stream = typeof(ScreenplayGuide).Assembly.GetManifestResourceStream(ResourceName)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal);
    }
}
