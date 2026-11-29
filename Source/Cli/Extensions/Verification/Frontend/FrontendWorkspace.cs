// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render;

namespace Cratis.Cli.Extensions.Verification.Frontend;

internal sealed class FrontendWorkspace : IDisposable
{
    readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("cratis-extension-frontend-");

    internal string Root => _directory.FullName;

    public void Dispose()
    {
        if (Directory.Exists(Root)) _directory.Delete(recursive: true);
    }

    internal async Task<string> Stage(string packageRoot, string entry, CancellationToken cancellationToken)
    {
        var source = new DirectoryInfo(packageRoot);
        RejectLink(source);
        var workspaceFromSource = Path.GetRelativePath(source.FullName, Root);
        if (IsRelativeWorkspace(workspaceFromSource))
        {
            throw new InvalidDataException("The temporary frontend workspace must be outside the package.");
        }

        var ignoreFile = new FileInfo(Path.Combine(source.FullName, ExtensionIgnoreFile.FileName));
        if (ignoreFile.Exists || ignoreFile.LinkTarget is not null)
        {
            RejectLink(ignoreFile);
            await CopyFile(ignoreFile.FullName, Path.Combine(Root, ExtensionIgnoreFile.FileName), cancellationToken);
        }
        var relativeEntry = RelativeEntry(source.FullName, entry);
        var destination = Directory.CreateDirectory(Path.Combine(Root, "node_modules", "__cratis_package"));
        var ignore = ExtensionIgnoreFile.Read(Root);
        await Copy(source, source.FullName, destination.FullName, ignore, cancellationToken);
        var stagedEntry = Path.Combine(destination.FullName, relativeEntry);
        if (!File.Exists(stagedEntry))
        {
            throw new InvalidDataException("The frontend entry is missing from the shipped package.");
        }

        await File.WriteAllTextAsync(Path.Combine(destination.FullName, "package.json"), "{\"type\":\"module\"}", cancellationToken);
        return stagedEntry;
    }

    static bool IsRelativeWorkspace(string path) => !Path.IsPathFullyQualified(path) &&
        !string.Equals(path, "..", StringComparison.Ordinal) && !path.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    static string RelativeEntry(string root, string entry)
    {
        var path = entry.Replace('\\', '/');
        if (Path.IsPathRooted(path) || path.Split('/').Any(segment => segment == ".." || segment.Contains(':')))
        {
            throw new InvalidDataException("The frontend entry must be a path inside the package.");
        }

        return Path.GetRelativePath(root, Path.GetFullPath(Path.Combine(root, path)));
    }

    static async Task Copy(DirectoryInfo source, string root, string destination, ExtensionIgnoreFile ignore, CancellationToken cancellationToken)
    {
        RejectLink(source);
        foreach (var item in source.EnumerateFileSystemInfos())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (item.Name.Contains('\\') || item.Name.Contains(':'))
            {
                throw new InvalidDataException("The frontend package contains an invalid path.");
            }

            var relative = Path.GetRelativePath(root, item.FullName).Replace(Path.DirectorySeparatorChar, '/');
            var directory = item.Attributes.HasFlag(FileAttributes.Directory);
            if (ignore.Ignores(relative) || (directory && ignore.Ignores(relative + "/"))) continue;
            RejectLink(item);

            var target = Path.Combine(destination, relative);
            if (directory)
            {
                Directory.CreateDirectory(target);
                await Copy(new DirectoryInfo(item.FullName), root, destination, ignore, cancellationToken);
            }
            else if (!string.Equals(relative, "package.json", StringComparison.OrdinalIgnoreCase))
            {
                await CopyFile(item.FullName, target, cancellationToken);
            }
        }
    }

    static async Task CopyFile(string source, string target, CancellationToken cancellationToken)
    {
        using var handle = WorkspaceFile.Open(source, cancellationToken);
        await using var input = new FileStream(handle, FileAccess.Read, bufferSize: 4096, isAsync: OperatingSystem.IsWindows());
        await using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 4096, useAsync: true);
        await input.CopyToAsync(output, cancellationToken);
    }

    static void RejectLink(FileSystemInfo item)
    {
        if (item.Attributes.HasFlag(FileAttributes.ReparsePoint) || item.LinkTarget is not null)
        {
            throw new InvalidDataException("Symbolic links are not supported in the frontend package.");
        }
    }
}
