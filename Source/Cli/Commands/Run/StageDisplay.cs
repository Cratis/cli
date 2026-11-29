// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Run;

internal static class StageDisplay
{
    internal static string Text(string value) => string.Concat(value.Where(c => !char.IsControl(c) && !IsBidiControl(c)));

    internal static StageRuntimeIssue Issue(StageRuntimeIssue issue) => issue with
    {
        Capability = Text(issue.Capability), Artifact = Text(issue.Artifact), Details = Text(issue.Details)
    };

    internal static StageRuntimeNote Note(StageRuntimeNote note) => note with
    {
        Code = Text(note.Code), Message = Text(note.Message), Source = note.Source is null ? null : Text(note.Source),
        Severity = note.Severity?.ValueKind == JsonValueKind.String ? JsonSerializer.SerializeToElement(Text(note.Severity.Value.GetString()!)) : note.Severity
    };

    /// <summary>Unicode 16.0.0 PropList.txt, Bidi_Control (the UCD used by .NET 11).</summary>
    /// <param name="c">The UTF-16 code unit to test.</param>
    /// <returns>Whether the code unit has the Bidi_Control property.</returns>
    static bool IsBidiControl(char c) => c is '\u061c' or >= '\u200e' and <= '\u200f' or >= '\u202a' and <= '\u202e' or >= '\u2066' and <= '\u2069';
}
