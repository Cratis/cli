// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Run;

internal static class StageDisplay
{
    internal static string Text(string value) => string.Concat(value.Where(c => !char.IsControl(c) && c is not ('\u200e' or '\u200f' or >= '\u202a' and <= '\u202e' or >= '\u2066' and <= '\u2069')));

    internal static StageRuntimeIssue Issue(StageRuntimeIssue issue) => StageAdmissionWarnings.BodyIssue(issue.Capability, issue.Details, issue.Location) is { } body
        ? body with { SourceLocation = issue.SourceLocation }
        : issue with
    {
        Capability = Text(issue.Capability), Artifact = Text(issue.Artifact), Details = Text(issue.Details)
    };

    internal static StageRuntimeNote Note(StageRuntimeNote note) => note with
    {
        Code = Text(note.Code), Message = Text(note.Message), Source = note.Source is null ? null : Text(note.Source),
        Severity = note.Severity?.ValueKind == JsonValueKind.String ? JsonSerializer.SerializeToElement(Text(note.Severity.Value.GetString()!)) : note.Severity
    };
}
