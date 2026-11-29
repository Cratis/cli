// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Cli.Commands.Run;

internal sealed partial record RunSourceLocation(FileSystemInfo Target, bool Seeded)
{
    // Stage display names are portable relative paths, never host paths.
    [GeneratedRegex(@"\A(?<code>STAGE-[A-Z]+-[0-9]+): (?<file>(?:[A-Za-z0-9_.-]+/)*[A-Za-z0-9_.-]+\.play):(?<line>[1-9][0-9]*): ", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    static partial Regex Prefix { get; }

    internal StageRuntimeIssue Translate(StageRuntimeIssue issue)
    {
        var match = Prefix.Match(issue.Details);
        if (!match.Success) return issue;
        var path = match.Groups["file"];
        var host = HostPath(path.Value);
        if (host is null) return issue;
        return issue with
        {
            Details = issue.Details.Remove(path.Index, path.Length).Insert(path.Index, host),
            SourceLocation = $"{host}:{match.Groups["line"].Value}",
            DiagnosticKind = $"{match.Groups["code"].Value}: {issue.Details[match.Length..]}"
        };
    }

    string? HostPath(string relative)
    {
        if (relative.Split('/').Any(segment => segment == "." || segment == "..")) return null;
        if (Seeded && !relative.StartsWith("model/", StringComparison.Ordinal)) return null;
        if (Seeded) relative = relative["model/".Length..];
        return Target switch
        {
            DirectoryInfo => Path.Combine(Target.FullName, relative.Replace('/', Path.DirectorySeparatorChar)),
            FileInfo when relative == "input.play" => Target.FullName,
            _ => null
        };
    }
}
