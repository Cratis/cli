// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Cli.Commands.Render;

namespace Cratis.Cli.Commands.Run;

/// <summary>
/// Writes the files of a run to a directory only the current user can open, and removes the directory when the run ends.
/// </summary>
public static class RunStackFiles
{
    const UnixFileMode DirectoryMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    const UnixFileMode OwnerOnlyFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    /// <summary>
    /// Creates the run directory.
    /// </summary>
    /// <returns>The directory.</returns>
    public static DirectoryInfo CreateRunDirectory()
    {
        var directory = Directory.CreateTempSubdirectory("cratis-run-");
        Restrict(directory.FullName, DirectoryMode);
        return directory;
    }

    /// <summary>
    /// Writes the planned directories and files.
    /// </summary>
    /// <param name="runDirectory">The run directory.</param>
    /// <param name="plan">The plan.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">The paths or legal documents in the plan cannot be staged.</exception>
    public static async Task Write(string runDirectory, RunStackPlan plan, CancellationToken cancellationToken)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(runDirectory));
        if (Attributes(root) is not { } attributes || !IsPlainDirectory(attributes))
        {
            throw new InvalidOperationException("The run folder must be a directory without a link.");
        }

        var directories = new HashSet<string>(StringComparer.Ordinal);
        var destinations = new HashSet<string>(OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
        foreach (var directory in plan.Directories)
        {
            ValidateDirectory(Destination(root, directory), root, directories);
        }

        var files = plan.Files.Select(file => (Path: ValidateFile(file.RelativePath), file.Content)).ToArray();
        var legal = plan.LegalDocuments.Select(document => (Path: ValidateFile(document.RelativePath), Document: document)).ToArray();
        if (destinations.Overlaps(directories)) throw new InvalidOperationException("The run plan uses a file path as a directory.");

        var sources = new List<(string Path, FileStream Stream)>();
        try
        {
            // Admit every source before creating anything. The same handles supply the staged copies.
            foreach (var (path, document) in legal) sources.Add((path, document.Open(cancellationToken)));

            foreach (var directory in directories) CreateDirectory(directory);
            foreach (var (path, content) in files) await WriteFile(path, content, cancellationToken);

            foreach (var (path, input) in sources)
            {
                await using var stream = CreateFile(path);
                await input.CopyToAsync(stream, cancellationToken);
            }
        }
        finally
        {
            foreach (var (_, stream) in sources) await stream.DisposeAsync();
        }

        string ValidateFile(string relativePath)
        {
            var path = Destination(root, relativePath);
            ValidateDirectory(Path.GetDirectoryName(path)!, root, directories);
            if (!destinations.Add(path) || Attributes(path) is not null)
            {
                throw new InvalidOperationException("A run file path is already in use.");
            }

            return path;
        }
    }

    /// <summary>
    /// Creates the folder onboarding emails are written to, and keeps it out of version control.
    /// </summary>
    /// <param name="projectRoot">The project root.</param>
    /// <returns>The folder.</returns>
    public static string CreateMailFolder(string projectRoot)
    {
        var folder = Path.Combine(projectRoot, ".cratis", "local", "mail");
        Directory.CreateDirectory(folder);
        Cratis.Environments.ProjectEnvironments.ForProject(projectRoot).EnsureLocalIgnored();
        return folder;
    }

    /// <summary>
    /// Removes the run directory and everything the run wrote to it.
    /// </summary>
    /// <param name="runDirectory">The run directory.</param>
    public static void Delete(string runDirectory)
    {
        try
        {
            if (Directory.Exists(runDirectory))
            {
                Directory.Delete(runDirectory, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A container that is still shutting down may hold a file open; the directory is in the temporary folder and only its owner can read it.
        }
    }

    static string Destination(string root, string relativePath)
    {
        var segments = relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (Path.IsPathRooted(relativePath) || segments.Any(IsInvalidSegment))
        {
            throw new InvalidOperationException("Run paths must name entries under the run folder.");
        }

        var path = Path.GetFullPath(relativePath, root);
        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        if (!path.StartsWith(prefix, StringComparison.Ordinal) || path.Length == prefix.Length)
        {
            throw new InvalidOperationException("Run paths must name entries under the run folder.");
        }

        if (OperatingSystem.IsWindows()) WorkspaceFile.ValidateWindowsPath(path);
        return path;
    }

    static bool IsInvalidSegment(string segment) =>
        segment.Length == 0 || segment.Equals(".", StringComparison.Ordinal) || segment.Equals("..", StringComparison.Ordinal) ||
        segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || (OperatingSystem.IsWindows() && IsWindowsAlias(segment));

    static bool IsWindowsAlias(string segment) => segment.EndsWith('.') || segment.EndsWith(' ');

    static void ValidateDirectory(string path, string root, HashSet<string> directories)
    {
        var ancestors = new Stack<string>();
        for (var current = path; current != root && !directories.Contains(current); current = Path.GetDirectoryName(current)!)
        {
            ancestors.Push(current);
        }

        foreach (var directory in ancestors)
        {
            if (Attributes(directory) is { } attributes && !IsPlainDirectory(attributes))
            {
                throw new InvalidOperationException("Run directories cannot use links or existing files.");
            }

            directories.Add(directory);
        }
    }

    static bool IsPlainDirectory(FileAttributes attributes) =>
        (attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == FileAttributes.Directory;

    static FileAttributes? Attributes(string path)
    {
        try { return File.GetAttributes(path); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    static void CreateDirectory(string directory)
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(directory);
        else Directory.CreateDirectory(directory, DirectoryMode);
        Restrict(directory, DirectoryMode);
    }

    static async Task WriteFile(string path, string content, CancellationToken cancellationToken)
    {
        await using var stream = CreateFile(path);
        await stream.WriteAsync(Encoding.UTF8.GetBytes(content), cancellationToken);
    }

    static FileStream CreateFile(string path)
    {
        // Set permissions at creation and never replace an entry, even if it appears after validation.
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = OwnerOnlyFile;
        return new(path, options);
    }

    static void Restrict(string path, UnixFileMode mode)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, mode);
        }
    }
}
