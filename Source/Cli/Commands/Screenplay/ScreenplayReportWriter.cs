// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;

namespace Cratis.Cli.Commands.Screenplay;

/// <summary>
/// Renders a generation report as plain text without the target or home folder in its messages.
/// </summary>
internal static class ScreenplayReportWriter
{
    internal static IEnumerable<string> TextFor(GenerationReportResult result, string targetDirectory, string homeDirectory)
    {
        if (result.Report is not { } report)
        {
            yield break;
        }

        yield return $"Generation report (schema {report.SchemaVersion})";
        yield return $"Generation: {result.Producer.Generation}; Screenplay: {result.Producer.Screenplay}";
        if (result.ReportBytes is { } digest)
        {
            yield return $"Report digest: {digest.Algorithm} v{digest.Version}: {digest.Value}";
        }

        yield return "Adapters:";
        foreach (var adapter in report.Adapters)
        {
            yield return $"  {adapter.Id} {adapter.Version}: {adapter.Outcome}";
        }

        yield return "Facts by disposition:";
        foreach (var group in report.Facts.GroupBy(fact => fact.Disposition).OrderBy(group => group.Key))
        {
            yield return $"  {group.Key}: {group.Count()}";
        }

        yield return "Observations:";
        var paths = new LocalPathRedaction(targetDirectory, homeDirectory, LocalPathRedaction.CurrentPlatform);
        var messages = result.Presentation.ToLookup(message => message.ObservationId, StringComparer.Ordinal);
        foreach (var observation in report.Observations.OrderByDescending(observation => observation.Severity))
        {
            yield return $"  {observation.Severity} {observation.Code} {observation.Disposition}{LocationFor(observation.Source)}";
            foreach (var message in messages[observation.Id])
            {
                yield return $"    {ScreenplayDiagnosticsWriter.MessageForText(paths.Apply(message.Message))}";
            }
        }
    }

    static string LocationFor(GenerationReportSourceRange? source) => source switch
    {
        { File: { } file } => $" {file.Project}/{file.Path}:{source.StartLine}",
        { Document: GenerationReportDocument.Generated } => $" generated Screenplay:{source.StartLine}",
        _ => string.Empty
    };
}
