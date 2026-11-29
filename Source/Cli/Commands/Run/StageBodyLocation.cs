// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Run;

/// <summary>The optional model-relative source coordinate supplied by Stage.</summary>
/// <param name="Path">The loader display path.</param>
/// <param name="Line">The one-based authored line.</param>
public sealed record StageBodyLocation(string? Path, int Line)
{
    internal bool IsValid => Line > 0 && Path is { Length: > 0 and <= 1024 } && Path.EndsWith(".play", StringComparison.Ordinal) &&
        Path.Split('/').All(ValidSegment);

    static bool ValidSegment(string segment) => segment.Length is > 0 and <= 255 && segment != "." && segment != ".." &&
        segment.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_');
}
