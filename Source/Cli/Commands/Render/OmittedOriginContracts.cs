// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Xml;
using System.Xml.Linq;
using Cratis.Cli.Commands.Screenplay;
using Cratis.Stage.Rendering.Cratis;

namespace Cratis.Cli.Commands.Render;

/// <summary>
/// Finds the origin contracts projects a previously rendered application references but this render was not given.
/// </summary>
/// <remarks>
/// The reference in the rendered project file is the only record of the option, so nothing else has to be kept in step with it.
/// </remarks>
internal static class OmittedOriginContracts
{
    /// <summary>
    /// The diagnostic code of the warning.
    /// </summary>
    internal const string Code = "CLI-RENDER-042";

    const string ContractsProjectSuffix = ".Events.Contracts.csproj";

    /// <summary>
    /// Compares the project file at the destination with the imports of this render.
    /// </summary>
    /// <param name="destination">The full path of the publication destination.</param>
    /// <param name="projectName">The project name of the application being rendered.</param>
    /// <param name="imports">The imports this render was given.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>One warning naming every omitted project, or none.</returns>
    internal static async Task<ImmutableArray<ScreenplayDiagnostic>> Check(string destination, string projectName, ImmutableArray<OriginContractsImport> imports, CancellationToken cancellationToken)
    {
        // By file name, so an origin that has moved is not reported as left out.
        var known = imports.Select(import => FileName(import.ProjectPath))
            .Append($"{projectName}{ContractsProjectSuffix}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var omitted = (await ReadReferences(Path.Combine(destination, $"{projectName}.csproj"), cancellationToken))
            .Where(reference => reference.EndsWith(ContractsProjectSuffix, StringComparison.OrdinalIgnoreCase) && !known.Contains(FileName(reference)))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return omitted.Length == 0
            ? []
            : [new(
                ScreenplayDiagnosticSeverity.Warning,
                Code,
                $"{projectName}.csproj references {string.Join(", ", omitted.Select(reference => $"'{reference}'"))}, but this render was given no matching --origin-contracts, so it generates local copies of the origin's events. Pass the option again to keep using the origin's event types.",
                null)];
    }

    static string FileName(string reference) => reference[(reference.LastIndexOfAny(['/', '\\']) + 1)..];

    static async Task<string[]> ReadReferences(string project, CancellationToken cancellationToken)
    {
        try
        {
            var bytes = await OriginContractsFiles.ReadBounded(project, cancellationToken);
            if (bytes is null)
            {
                return [];
            }

            await using var stream = new MemoryStream(bytes);
            var document = await XDocument.LoadAsync(stream, LoadOptions.None, cancellationToken);
            return [.. document.Descendants()
                .Where(element => element.Name.LocalName == "ProjectReference")
                .Select(element => element.Attribute("Include")?.Value)
                .OfType<string>()];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or XmlException)
        {
            // Advisory only: publication itself reports a project file it cannot use.
            return [];
        }
    }
}
