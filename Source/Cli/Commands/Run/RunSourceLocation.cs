// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Run;

internal sealed record RunSourceLocation(FileSystemInfo Target, bool Seeded)
{
    internal StageRuntimeIssue Translate(StageRuntimeIssue issue)
    {
        if (issue.Location is not { IsValid: true } location) return issue;
        var display = location.Path!;
        var relative = display;
        if (Seeded) relative = display.StartsWith("model/", StringComparison.Ordinal) ? display[6..] : null;
        var candidate = Target switch
        {
            DirectoryInfo when relative is not null => Path.Combine(Target.FullName, relative.Replace('/', Path.DirectorySeparatorChar)),
            FileInfo when relative == "input.play" => Target.FullName,
            _ => null
        };
        var root = Target is FileInfo file ? file.DirectoryName! : Target.FullName;
        var path = candidate is not null && MountedFile.IsWithin(root, candidate) ? candidate : display;
        return issue with { SourceLocation = $"{StageDisplay.Text(path)}:{location.Line}" };
    }
}
