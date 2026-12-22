// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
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
        var target = DirectoryPattern(targetDirectory);
        var home = DirectoryPattern(homeDirectory);
        var messages = result.Presentation.ToLookup(message => message.ObservationId, StringComparer.Ordinal);
        foreach (var observation in report.Observations.OrderByDescending(observation => observation.Severity))
        {
            yield return $"  {observation.Severity} {observation.Code} {observation.Disposition}{LocationFor(observation.Source)}";
            foreach (var message in messages[observation.Id])
            {
                yield return $"    {MessageFor(message.Message, target, home)}";
            }
        }
    }

    static string LocationFor(GenerationReportSourceRange? source) => source switch
    {
        { File: { } file } => $" {file.Project}/{file.Path}:{source.StartLine}",
        { Document: GenerationReportDocument.Generated } => $" generated Screenplay:{source.StartLine}",
        _ => string.Empty
    };

    static string MessageFor(string message, Regex? target, Regex? home)
    {
        // Use the target first so its paths stay relative even when the target is under the user's home.
        var relative = target?.Replace(message, ".") ?? message;
        return ScreenplayDiagnosticsWriter.MessageForText(home?.Replace(relative, "~") ?? relative);
    }

    static Regex? DirectoryPattern(string directory)
    {
        var path = directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (path.Length == 0)
        {
            return null;
        }

        var options = OperatingSystem.IsWindows() ? RegexOptions.CultureInvariant | RegexOptions.IgnoreCase : RegexOptions.CultureInvariant;

        // A folder prefix in a different path is not a match (for example, /home/ann vs /home/anna).
        var pattern = $$"""(?:(?<=file://)|(?<![\w/\\])){{Regex.Escape(path)}}(?=$|[/\\\s"'`\]}),;:]|\.(?=$|\s))""";
        return new Regex(pattern, options, TimeSpan.FromSeconds(1));
    }
}
