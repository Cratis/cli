// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Ai;

/// <summary>A resolved Cratis AI corpus. A corpus this CLI downloaded is deleted on dispose; a supplied checkout never is.</summary>
/// <param name="Path">The corpus checkout path.</param>
/// <param name="Downloaded">Whether this CLI downloaded the checkout, and so owns it.</param>
public sealed class AiCorpus(string Path, bool Downloaded) : IDisposable
{
    /// <summary>Gets the corpus checkout path.</summary>
    public string Path { get; } = Path;

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Downloaded) DeleteFolder(Path);
    }

    internal static void DeleteFolder(string path)
    {
        try
        {
            var directory = new DirectoryInfo(path);
            if (directory.Exists || directory.LinkTarget is not null) DeleteEntry(directory);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A leftover temp folder must not turn a finished run into a failure.
        }
    }

    static void DeleteEntry(FileSystemInfo entry)
    {
        var reparsePoint = entry.Attributes.HasFlag(FileAttributes.ReparsePoint) || entry.LinkTarget is not null;
        if (entry is DirectoryInfo directory)
        {
            if (!reparsePoint)
            {
                foreach (var child in directory.EnumerateFileSystemInfos()) DeleteEntry(child);
            }
        }
        else if (!reparsePoint)
        {
            // Git writes its pack files read-only, which prevents deletion on Windows.
            entry.Attributes = FileAttributes.Normal;
        }
        entry.Delete();
    }
}
