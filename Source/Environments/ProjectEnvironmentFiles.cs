// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Environments;

/// <summary>
/// Keeps environment storage paths beneath the selected project root.
/// </summary>
/// <param name="projectRoot">The selected project directory.</param>
internal sealed class ProjectEnvironmentFiles(string projectRoot)
{
    readonly string _prefix = Path.EndsInDirectorySeparator(projectRoot) ? projectRoot : projectRoot + Path.DirectorySeparatorChar;

    internal static bool IsLink(FileSystemInfo entry)
    {
        var attributes = entry.Attributes;
        return (attributes != (FileAttributes)(-1) && attributes.HasFlag(FileAttributes.ReparsePoint)) || entry.LinkTarget is not null;
    }

    internal void Check(string path)
    {
        var fullPath = Path.GetFullPath(path);
        if (!fullPath.StartsWith(_prefix, StringComparison.Ordinal) || fullPath.Length == _prefix.Length)
        {
            throw new EnvironmentException("Environment storage must stay within the project directory.");
        }

        var current = _prefix;
        foreach (var component in fullPath[_prefix.Length..].Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current, component);
            if (IsLink(new FileInfo(current)))
            {
                throw new EnvironmentException("Environment storage paths must not contain links or reparse points.");
            }
        }
    }

    internal FileStream? OpenRead(string path)
    {
        Check(path);
        if (!File.Exists(path))
        {
            return null;
        }

        var stream = File.OpenRead(path);
        try
        {
            Check(path);
            return stream;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    internal string? ReadText(string path)
    {
        using var stream = OpenRead(path);
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal void WriteText(string path, string contents)
    {
        Check(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Write(path, stream => stream.Write(Encoding.UTF8.GetBytes(contents)));
    }

    internal void Write(string path, Action<Stream> write)
    {
        Check(path);
        var directory = Path.GetDirectoryName(path)!;
        var temporary = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
        var options = new FileStreamOptions { Access = FileAccess.Write, Mode = FileMode.CreateNew, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        var created = false;
        try
        {
            using (var stream = new FileStream(temporary, options))
            {
                created = true;
                write(stream);
            }

            Check(temporary);
            Check(path);
            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            if (created)
            {
                TryRemoveTemporary(temporary);
            }

            throw;
        }
    }

    internal void Delete(string path)
    {
        Check(path);
        File.Delete(path);
    }

    void TryRemoveTemporary(string path)
    {
        try
        {
            Delete(path);
        }
        catch (Exception error) when (error is EnvironmentException or IOException or UnauthorizedAccessException)
        {
            // Keep the original write failure.
        }
    }
}
