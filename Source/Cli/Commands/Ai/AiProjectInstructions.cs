// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Cli.Commands.Ai;

/// <summary>Finds a project's own instructions and splits them into the managed project concern files.</summary>
static class AiProjectInstructions
{
    internal const string RelativePath = $"{PathPrefix}.md";
    const string PathPrefix = $"{AiCorpusSynchronizer.ManagedRoot}/rules/project";
    const string GeneralRules = $"{AiCorpusSynchronizer.ManagedRoot}/rules/general.md";
    const string SharedRulesFirst = $"First, read the shared rules at `{GeneralRules}` from the repository root.";
    const string ConcernsHeading = "## Project concerns\n\nRead every concern below before working in this repository. Together they are the project-owned instructions and override conflicting shared guidance.";

    static readonly string[] _legacyPaths = [".cratis/PROJECT.md", ".ai/PROJECT.md", ".agents/PROJECT.md"];

    internal static bool IsProjectOwned(string projectRelativePath) => projectRelativePath.StartsWith(PathPrefix, StringComparison.OrdinalIgnoreCase);

    internal static string? Find(DirectoryInfo project)
    {
        var destination = Path.Combine(project.FullName, RelativePath);
        if (File.Exists(destination)) return destination;
        return _legacyPaths.Select(candidate => Path.Combine(project.FullName, candidate)).FirstOrDefault(File.Exists);
    }

    internal static Migration? Plan(DirectoryInfo project, string? source, AiFileOperations operations)
    {
        if (source is null) return null;
        var destination = Path.Combine(project.FullName, RelativePath);
        var concernsDirectory = Path.Combine(Path.GetDirectoryName(destination)!, "project");
        if (Directory.Exists(concernsDirectory)) return source == destination ? PlanIndexUpdate(new(destination), operations) : null;

        operations.Observe("read", source);
        var lines = File.ReadAllText(source).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var headingIndexes = FindHeadings(lines);
        if (headingIndexes.Count == 0) return new(new(source), new(destination), null, []);

        var sections = PlanSections(new DirectoryInfo(concernsDirectory), lines, headingIndexes);
        foreach (var section in sections)
        {
            RequireUsableName(source, section);
            operations.Ownership?.BeforeMutation(section.Path.FullName, "migration preflight");
        }
        var preamble = string.Join('\n', lines[..headingIndexes[0]]).TrimEnd();
        var index = $"{SharedRulesFirst}\n\n{preamble}\n\n{ConcernsHeading}\n\n{string.Join('\n', sections.Select(section => section.Link))}\n";
        return new(new(source), new(destination), index, sections);
    }

    internal static void Migrate(DirectoryInfo project, Migration? migration, List<string> actions, AiFileOperations operations)
    {
        if (migration is null) return;
        var destination = migration.Destination.FullName;
        if (migration.OriginalIndexHash is { } originalHash)
        {
            UpdateIndex(destination, migration.Index!, originalHash, operations);
            actions.Add($"Updated the shared rules reference in {RelativePath}");
            return;
        }
        operations.CreateDirectoryFor(destination);
        if (migration.Index is null)
        {
            if (!AiCorpusSynchronizer.PathExists(destination)) operations.Copy(migration.Source.FullName, destination);
            return;
        }

        operations.CreateDirectory(Path.Combine(Path.GetDirectoryName(destination)!, "project"));
        foreach (var section in migration.Sections) operations.WriteAllText(section.Path.FullName, section.Content);
        operations.WriteAllText(destination, migration.Index);
        actions.Add($"Split {Path.GetRelativePath(project.FullName, migration.Source.FullName).Replace('\\', '/')} into {RelativePath} and {RelativePath[..^3]}/");
    }

    static Migration? PlanIndexUpdate(FileInfo destination, AiFileOperations operations)
    {
        operations.Ownership?.BeforeMutation(destination.FullName, "read");
        var bytes = File.ReadAllBytes(destination.FullName);
        var original = Encoding.UTF8.GetString(bytes);
        if (original.Contains(GeneralRules, StringComparison.Ordinal) || !IsGeneratedIndex(original)) return null;
        if (!bytes.AsSpan().SequenceEqual(Encoding.UTF8.GetBytes(original))) return null;

        var newline = original.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var start = original.StartsWith('\uFEFF') ? 1 : 0;
        var index = original.Insert(start, $"{SharedRulesFirst}{newline}{newline}");
        return new(destination, destination, index, [], AiCorpusSynchronizer.Hash(bytes));
    }

    static bool IsGeneratedIndex(string index) => index.Replace("\r\n", "\n", StringComparison.Ordinal).Contains(ConcernsHeading, StringComparison.Ordinal) &&
        index.Contains($"]({PathPrefix}/", StringComparison.Ordinal);

    static void UpdateIndex(string destination, string index, string originalHash, AiFileOperations operations) =>
        operations.WriteAllBytesAtomically(destination, Encoding.UTF8.GetBytes(index), () =>
        {
            if (AiCorpusSynchronizer.Hash(File.ReadAllBytes(destination)) != originalHash)
            {
                throw new IOException($"'{RelativePath}' changed during synchronization. Run again to keep the latest project instructions.");
            }
        });

    static void RequireUsableName(string source, Section section)
    {
        try
        {
            AiOwnershipPlan.Canonical($"rules/project/{section.Path.Name}");
        }
        catch (AiMcpConfigurationInvalid)
        {
            throw new AiMcpConfigurationInvalid($"Cannot split {Path.GetFileName(source)} into project concerns: its heading would become '{section.Path.Name}', which is a reserved file name. Rename that heading in {source} and run again.");
        }
    }

    static List<int> FindHeadings(string[] lines)
    {
        var headingIndexes = new List<int>();
        var insideCodeFence = false;
        for (var index = 0; index < lines.Length; index++)
        {
            if (lines[index].TrimStart().StartsWith("```", StringComparison.Ordinal)) insideCodeFence = !insideCodeFence;
            else if (!insideCodeFence && lines[index].StartsWith("## ", StringComparison.Ordinal)) headingIndexes.Add(index);
        }
        return headingIndexes;
    }

    static Section[] PlanSections(DirectoryInfo concernsDirectory, string[] lines, List<int> headingIndexes)
    {
        HashSet<string> usedNames = [with(StringComparer.Ordinal)];
        var sections = new List<Section>();
        for (var sectionIndex = 0; sectionIndex < headingIndexes.Count; sectionIndex++)
        {
            var start = headingIndexes[sectionIndex];
            var end = sectionIndex + 1 < headingIndexes.Count ? headingIndexes[sectionIndex + 1] : lines.Length;
            var title = lines[start][3..].Trim();
            var name = UniqueName(Slug(title), usedNames);
            var content = string.Join('\n', lines[start..end]).TrimEnd();
            sections.Add(new(new(Path.Combine(concernsDirectory.FullName, $"{name}.md")), $"---\napplyTo: \"**/*\"\n---\n\n{content}\n", $"- [{title}]({RelativePath[..^3]}/{name}.md)"));
        }
        return [.. sections];
    }

    static string UniqueName(string baseName, HashSet<string> usedNames)
    {
        var name = baseName;
        var suffix = 2;
        while (!usedNames.Add(name)) name = $"{baseName}-{suffix++}";
        return name;
    }

    static string Slug(string value)
    {
        var slug = new StringBuilder();
        foreach (var character in value.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character)) slug.Append(character);
            else if (slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        }
        return slug.ToString().Trim('-') is { Length: > 0 } result ? result : "instructions";
    }

    internal sealed record Migration(FileInfo Source, FileInfo Destination, string? Index, Section[] Sections, string? OriginalIndexHash = null);
    internal sealed record Section(FileInfo Path, string Content, string Link);
}
