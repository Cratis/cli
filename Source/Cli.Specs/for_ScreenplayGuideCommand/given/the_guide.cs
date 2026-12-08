// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_ScreenplayGuideCommand.given;

public class the_guide : for_ValidateScreenplayCommand.given.a_completeness_cli_process
{
    protected string _guide;
    protected JsonElement _summary;
    protected IReadOnlyList<GuideFence> _fences;

    void Establish()
    {
        _guide = ScreenplayGuide.Read();
        _fences = GuideFence.Parse(_guide);
    }

    protected IEnumerable<GuideFence> Complete => _fences.Where(fence => fence.Language == "screenplay" && fence.Marker.Length == 0);

    protected IEnumerable<GuideFence> Expectations => _fences.Where(fence => fence.Language == "screenplay" && fence.Marker.StartsWith("expect", StringComparison.Ordinal));

    /// <summary>
    /// Validates a document with executable binding and Cratis target admission. Afterwards the summary is in
    /// <see cref="_summary"/> and the error and warning codes are the result.
    /// </summary>
    /// <param name="source">The document text.</param>
    /// <returns>The distinct error and warning codes the document produces.</returns>
    protected async Task<string[]> Validate(string source)
    {
        await File.WriteAllTextAsync(_document, source);
        await Run("--executable", "--target", "cratis", "--name", "App", "--warnaserror");
        _summary = JsonElement.Parse(_output);
        var codes = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var line in _error.Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(line => line.StartsWith('{')))
        {
            using var document = JsonDocument.Parse(line);
            if (!document.RootElement.TryGetProperty("diagnostics", out var diagnostics)) continue;
            foreach (var diagnostic in diagnostics.EnumerateArray())
            {
                if (diagnostic.GetProperty("severity").GetString() is var severity && (string.Equals(severity, "error", StringComparison.Ordinal) || string.Equals(severity, "warning", StringComparison.Ordinal))) codes.Add(diagnostic.GetProperty("code").GetString()!);
            }
        }

        return [.. codes];
    }
}
