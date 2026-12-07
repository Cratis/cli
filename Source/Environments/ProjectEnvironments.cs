// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Environments;

/// <summary>
/// The environments of one project: the committed files in <c language="csharp">.cratis/environments</c> and the per-user selection in <c language="csharp">.cratis/local</c>.
/// </summary>
public class ProjectEnvironments
{
    /// <summary>
    /// The environment variable that overrides the selection file.
    /// </summary>
    public const string EnvironmentVariable = "CRATIS_ENVIRONMENT";

    /// <summary>
    /// The ignore entry that keeps the per-user selection out of version control.
    /// </summary>
    public const string LocalIgnoreEntry = ".cratis/local/";

    readonly ProjectEnvironmentFiles _files;
    string? _stateDirectory;

    ProjectEnvironments(string projectRoot, string? stateDirectory = null)
    {
        ProjectRoot = projectRoot;
        _files = new(projectRoot);
        _stateDirectory = stateDirectory;
    }

    /// <summary>
    /// Gets the project root: the folder that holds <c language="csharp">.cratis</c>.
    /// </summary>
    public string ProjectRoot { get; }

    /// <summary>
    /// Gets the folder holding the environment files.
    /// </summary>
    public string EnvironmentsDirectory => Path.Combine(ProjectRoot, ".cratis", "environments");

    /// <summary>
    /// Gets the path of the per-user selection file.
    /// </summary>
    public string SelectionFile => Path.Combine(ProjectRoot, ".cratis", "local", "selected-environment");

    internal string StateDirectory => _stateDirectory ??= EnvironmentStateDirectory.For(ProjectRoot);

    string IgnoreFile => Path.Combine(ProjectRoot, ".gitignore");

    /// <summary>
    /// Creates the environments of a known project root.
    /// </summary>
    /// <param name="projectRoot">The project root.</param>
    /// <returns>The environments.</returns>
    public static ProjectEnvironments ForProject(string projectRoot) => new(Path.GetFullPath(projectRoot));

    /// <summary>
    /// Finds the project root by walking up from a folder to the nearest <c language="csharp">.cratis</c> folder (ignoring the one in the user profile),
    /// then to the nearest Git root, and otherwise using the folder itself.
    /// </summary>
    /// <param name="start">The folder to start from.</param>
    /// <returns>The environments of the project found.</returns>
    public static ProjectEnvironments Discover(string start)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var full = Path.GetFullPath(start);
        for (var directory = new DirectoryInfo(full); directory is not null; directory = directory.Parent)
        {
            var isHome = string.Equals(directory.FullName.TrimEnd(Path.DirectorySeparatorChar), home.TrimEnd(Path.DirectorySeparatorChar), StringComparison.Ordinal);
            if (!isHome && HasProjectMarker(directory))
            {
                return new(directory.FullName);
            }
        }

        for (var directory = new DirectoryInfo(full); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, ".git")) || File.Exists(Path.Combine(directory.FullName, ".git")))
            {
                return new(directory.FullName);
            }
        }

        return new(full);
    }

    /// <summary>
    /// Gets the path of an environment's file.
    /// </summary>
    /// <param name="name">The environment name.</param>
    /// <returns>The path.</returns>
    public string PathFor(string name) => Path.Combine(EnvironmentsDirectory, $"{EnvironmentName.Validate(name)}.yaml");

    /// <summary>
    /// Determines whether an environment exists.
    /// </summary>
    /// <param name="name">The environment name.</param>
    /// <returns>True when its file exists.</returns>
    public bool Exists(string name)
    {
        var path = PathFor(name);
        _files.Check(path);
        return File.Exists(path);
    }

    /// <summary>
    /// Lists the environment names, sorted.
    /// </summary>
    /// <returns>The names.</returns>
    public IReadOnlyList<string> List()
    {
        _files.Check(EnvironmentsDirectory);
        if (!Directory.Exists(EnvironmentsDirectory))
        {
            return [];
        }

        var names = new List<string>();
        foreach (var path in Directory.EnumerateFileSystemEntries(EnvironmentsDirectory, "*.yaml"))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            if (EnvironmentName.IsValid(name))
            {
                _files.Check(path);
                if (File.Exists(path))
                {
                    names.Add(name);
                }
            }
        }

        names.Sort(StringComparer.Ordinal);
        return names;
    }

    /// <summary>
    /// Loads the document of an environment.
    /// </summary>
    /// <param name="name">The environment name.</param>
    /// <returns>The document.</returns>
    /// <exception cref="EnvironmentNotFoundException">Thrown when the environment does not exist.</exception>
    public EnvironmentDocument Load(string name) => Read(name)?.Document ?? throw new EnvironmentNotFoundException(name);

    /// <summary>
    /// Saves the document of an environment, replacing the file atomically.
    /// </summary>
    /// <param name="name">The environment name.</param>
    /// <param name="document">The document.</param>
    public void Save(string name, EnvironmentDocument document) => _files.WriteText(PathFor(name), EnvironmentYaml.Write(document));

    /// <summary>
    /// Deletes an environment file. A selection of that environment is cleared.
    /// </summary>
    /// <param name="name">The environment name.</param>
    /// <returns>True when a file was deleted.</returns>
    public bool Delete(string name)
    {
        if (!Exists(name))
        {
            return false;
        }

        var clearSelection = string.Equals(ReadSelection(), name, StringComparison.Ordinal);
        _files.Delete(PathFor(name));
        if (clearSelection)
        {
            _files.Delete(SelectionFile);
        }

        return true;
    }

    /// <summary>
    /// Records the per-user selection and makes sure the ignore file keeps it out of version control.
    /// </summary>
    /// <param name="name">The environment name.</param>
    public void Select(string name)
    {
        _files.Check(PathFor(name));
        _files.Check(SelectionFile);
        EnsureLocalIgnored();
        _files.WriteText(SelectionFile, name + Environment.NewLine);
    }

    /// <summary>
    /// Resolves the effective environment. Precedence: the explicit option, <c language="csharp">CRATIS_ENVIRONMENT</c>, the selection file, then <c language="csharp">development</c>.
    /// </summary>
    /// <param name="explicitName">The value of <c language="csharp">--environment</c> / <c language="csharp">-e</c>, if any.</param>
    /// <returns>The environment and where it came from.</returns>
    public SelectedEnvironment Resolve(string? explicitName)
    {
        if (!string.IsNullOrWhiteSpace(explicitName))
        {
            return new(EnvironmentName.Validate(explicitName.Trim()), SelectionSource.Option);
        }

        var variable = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(variable))
        {
            return new(EnvironmentName.Validate(variable.Trim()), SelectionSource.EnvironmentVariable);
        }

        var selected = ReadSelection();
        return selected is not null && EnvironmentName.IsValid(selected)
            ? new(selected, SelectionSource.SelectionFile)
            : new(EnvironmentName.Default, SelectionSource.Default);
    }

    /// <summary>
    /// Adds <see cref="LocalIgnoreEntry"/> to the project's <c language="csharp">.gitignore</c> when it is missing.
    /// </summary>
    /// <returns>True when the file was changed.</returns>
    public bool EnsureLocalIgnored()
    {
        var existing = _files.ReadText(IgnoreFile) ?? string.Empty;
        var covered = existing.Split('\n').Select(line => line.Trim().TrimEnd('/')).Any(line => string.Equals(line, ".cratis/local", StringComparison.Ordinal) || string.Equals(line, "/.cratis/local", StringComparison.Ordinal) || string.Equals(line, ".cratis/local/*", StringComparison.Ordinal));
        if (covered)
        {
            return false;
        }

        var prefix = existing.Length == 0 || existing.EndsWith('\n') ? string.Empty : Environment.NewLine;
        _files.AppendText(IgnoreFile, $"{prefix}{LocalIgnoreEntry}{Environment.NewLine}");
        return true;
    }

    internal static ProjectEnvironments ForProject(string projectRoot, string stateDirectory) => new(Path.GetFullPath(projectRoot), stateDirectory);

    internal static string ChangedMessage(string name) => $"The configuration of environment '{name}' was changed by another process. Run the command again.";

    internal (EnvironmentDocument Document, string Revision)? Read(string name)
    {
        var text = _files.ReadText(PathFor(name));
        return text is null ? null : (EnvironmentYaml.Parse(text), RevisionOf(text));
    }

    internal string Save(string name, EnvironmentDocument document, string? expectedRevision)
    {
        var path = PathFor(name);
        var output = EnvironmentYaml.Write(document);
        var current = _files.ReadText(path);
        if (!string.Equals(current is null ? null : RevisionOf(current), expectedRevision, StringComparison.Ordinal))
        {
            throw new EnvironmentException(ChangedMessage(name));
        }

        _files.WriteText(path, output);
        return RevisionOf(output);
    }

    static string RevisionOf(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    static bool HasProjectMarker(DirectoryInfo directory)
    {
        var marker = new DirectoryInfo(Path.Combine(directory.FullName, ".cratis"));
        return marker.Exists || ProjectEnvironmentFiles.IsLink(marker);
    }

    string? ReadSelection()
    {
        var text = _files.ReadText(SelectionFile)?.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }
}
