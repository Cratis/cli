// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Cratis.Cli.Commands.Run;

internal static partial class StageProjectPath
{
    internal static string? Resolve(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.Contains('\0', StringComparison.Ordinal)) return null;

        try
        {
            return ExistingProjectDirectory(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    internal static bool Same(string? left, string? right)
    {
        if (left is null || right is null) return false;
        if (string.Equals(left, right, StringComparison.Ordinal)) return true;
        if (!string.Equals(left, right, StringComparison.OrdinalIgnoreCase)) return false;

        // Both paths resolved successfully. A case-only difference is equivalent only when it does not
        // identify a second on-disk entry. macOS and Windows also support case-sensitive directories.
        try
        {
            for (string? a = left, b = right; a is not null && b is not null; a = Path.GetDirectoryName(a), b = Path.GetDirectoryName(b))
            {
                if (!SameEntry(a, b)) return false;
            }
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    static string? ExistingProjectDirectory(string path)
    {
        var resolved = OperatingSystem.IsWindows() ? WindowsPath(path) : UnixPath(path);
        if (resolved is null) return null;
        if (Directory.Exists(resolved)) return Path.TrimEndingDirectorySeparator(resolved);

        // A single-file run mounts the .play file, but the project is the folder it was run from.
        return File.Exists(resolved) && Path.GetDirectoryName(path) is { } directory ? Resolve(directory) : null;
    }

    static bool SameEntry(string left, string right)
    {
        var name = Path.GetFileName(left);
        return string.Equals(name, Path.GetFileName(right), StringComparison.Ordinal)
            || Path.GetDirectoryName(left) is not { } parent
            || Directory.EnumerateFileSystemEntries(parent).Count(entry => string.Equals(Path.GetFileName(entry), name, StringComparison.OrdinalIgnoreCase)) == 1;
    }

    static string? UnixPath(string path)
    {
        var resolved = RealPath(path, 0);
        if (resolved == 0) return null;
        try { return Marshal.PtrToStringUTF8(resolved); }
        finally { Free(resolved); }
    }

    static unsafe string? WindowsPath(string path)
    {
        using var handle = OpenWindowsPath(path, 0, 7, 0, 3, 0x02000000, 0); // OPEN_EXISTING, backup semantics for directories.
        if (handle.IsInvalid) return null;
        Span<char> buffer = stackalloc char[32768];
        fixed (char* characters = buffer)
        {
            var size = GetWindowsPath(handle, characters, (uint)buffer.Length, 0);
            return size > 0 && size < buffer.Length ? new(buffer[..(int)size]) : null;
        }
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("libc", EntryPoint = "realpath", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint RealPath(string path, nint resolved);

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("libc", EntryPoint = "free")]
    private static partial void Free(nint pointer);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle OpenWindowsPath(string path, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW")]
    private static unsafe partial uint GetWindowsPath(SafeFileHandle handle, char* buffer, uint length, uint flags);
}
