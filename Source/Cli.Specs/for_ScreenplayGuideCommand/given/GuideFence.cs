// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_ScreenplayGuideCommand.given;

/// <summary>
/// A fenced code block of the authoring card.
/// </summary>
/// <param name="Language">The language word that opens the fence.</param>
/// <param name="Marker">The marker words after the language, such as <c language="text">expect PLAY0008</c>; empty for a complete document.</param>
/// <param name="Body">The text between the fences.</param>
public sealed record GuideFence(string Language, string Marker, string Body)
{
    /// <summary>
    /// Gets the diagnostic codes an <c language="text">expect</c> fence must produce.
    /// </summary>
    public IReadOnlyList<string> ExpectedCodes => Marker.StartsWith("expect ", StringComparison.Ordinal)
        ? Marker["expect ".Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries)
        : [];

    /// <summary>
    /// Splits the card into its fences.
    /// </summary>
    /// <param name="guide">The card text.</param>
    /// <returns>The fences, in document order.</returns>
    public static IReadOnlyList<GuideFence> Parse(string guide)
    {
        var fences = new List<GuideFence>();
        string? opening = null;
        var body = new List<string>();
        foreach (var line in guide.Split('\n'))
        {
            if (!line.StartsWith("```", StringComparison.Ordinal))
            {
                if (opening is not null) body.Add(line);
                continue;
            }

            if (opening is null)
            {
                opening = line[3..].Trim();
                continue;
            }

            var words = opening.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            fences.Add(new(words.Length > 0 ? words[0] : string.Empty, words.Length > 1 ? words[1] : string.Empty, string.Join('\n', body) + "\n"));
            opening = null;
            body.Clear();
        }

        return fences;
    }
}
