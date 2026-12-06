// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using NuGet.Versioning;

namespace Cratis.Cli.Commands.Ai;

/// <summary>Reads literal package versions without evaluating MSBuild projects or restoring dependencies.</summary>
sealed class AiMigrationPackageVersions
{
    static readonly EnumerationOptions _enumeration = new() { AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = true };
    readonly Dictionary<string, HashSet<int>> _nuget = [with(StringComparer.OrdinalIgnoreCase)];
    readonly Dictionary<string, HashSet<int>> _npm = [with(StringComparer.Ordinal)];

    internal AiMigrationPackageVersions(string projectPath) => Scan(projectPath);

    internal bool ContainsNuGet(string package, int major) => Contains(_nuget, package, major);

    internal bool ContainsNpm(string package, int major) => Contains(_npm, package, major);

    static bool Contains(Dictionary<string, HashSet<int>> packages, string package, int major) =>
        packages.TryGetValue(package, out var versions) && versions.Contains(major);

    static void Record(Dictionary<string, HashSet<int>> packages, string? package, string? version)
    {
        if (string.IsNullOrWhiteSpace(package) || !NuGetVersion.TryParse(version, out var parsed)) return;
        if (!packages.TryGetValue(package, out var majors)) packages.Add(package, majors = []);
        majors.Add(parsed.Major);
    }

    static IEnumerable<string> PackageFiles(string projectPath)
    {
        foreach (var entry in new DirectoryInfo(projectPath).EnumerateFileSystemInfos("*", _enumeration))
        {
            if (entry is FileInfo file && IsDeclaration(file)) yield return file.FullName;
            if (entry is not DirectoryInfo directory || !ShouldDescend(directory)) continue;
            foreach (var nested in PackageFiles(directory.FullName)) yield return nested;
        }
    }

    static bool ShouldDescend(DirectoryInfo directory) => !directory.Name.StartsWith('.') && directory.Name is not ("node_modules" or "bin" or "obj");

    static bool IsDeclaration(FileInfo file) => string.Equals(file.Name, "package.json", StringComparison.Ordinal) ||
        string.Equals(file.Name, "Directory.Packages.props", StringComparison.Ordinal) ||
        string.Equals(file.Extension, ".csproj", StringComparison.OrdinalIgnoreCase);

    static string NpmVersion(string declaration)
    {
        var version = declaration.Trim();
        if (version.StartsWith('^') || version.StartsWith('~')) version = version[1..];
        return version.StartsWith('v') ? version[1..] : version;
    }

    void Scan(string projectPath)
    {
        string[] files;
        try
        {
            files = [.. PackageFiles(projectPath)];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Detection is advisory; a directory that disappears or cannot be read must not block a corpus command.
            return;
        }

        foreach (var path in files)
        {
            try
            {
                if (Path.GetFileName(path) == "package.json") ReadNpm(path);
                else ReadNuGet(path);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or XmlException or JsonException)
            {
                // Detection is advisory; an unreadable package declaration must not block a corpus command.
            }
        }
    }

    void ReadNuGet(string path)
    {
        using var reader = XmlReader.Create(path);
        var document = XDocument.Load(reader);
        foreach (var item in document.Descendants().Where(item => string.Equals(item.Name.LocalName, "PackageReference", StringComparison.Ordinal) || string.Equals(item.Name.LocalName, "PackageVersion", StringComparison.Ordinal)))
        {
            var package = (string?)item.Attribute("Include") ?? (string?)item.Attribute("Update");
            var version = (string?)item.Attribute("Version") ?? (string?)item.Element(item.Name.Namespace + "Version");
            Record(_nuget, package, version);
        }
    }

    void ReadNpm(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        if (document.RootElement.ValueKind != JsonValueKind.Object) return;
        ReadNpmDependencies(document.RootElement, "dependencies");
        ReadNpmDependencies(document.RootElement, "devDependencies");
    }

    void ReadNpmDependencies(JsonElement manifest, string section)
    {
        if (!manifest.TryGetProperty(section, out var packages) || packages.ValueKind != JsonValueKind.Object) return;
        foreach (var package in packages.EnumerateObject())
        {
            if (package.Value.ValueKind == JsonValueKind.String) Record(_npm, package.Name, NpmVersion(package.Value.GetString()!));
        }
    }
}
