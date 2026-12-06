// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Text;
using Cratis.Cli.Commands.Render;
using Microsoft.Win32.SafeHandles;

namespace Cratis.Cli.Commands.Run;

internal sealed partial record LegalDocument(string ModelRoot, string Source, string RelativePath)
{
    static readonly UTF8Encoding _pathEncoding = new(false, throwOnInvalidBytes: true);

    /// <summary> Keeps the planner's early missing-file diagnostic. Admission happens on the opened handle. </summary>
    /// <exception cref="InvalidOperationException">The model does not name an existing legal document.</exception>
    internal void RequireSource()
    {
        if (!File.Exists(SourcePath(Path.GetFullPath(ModelRoot)))) throw Rejected();
    }

    internal FileStream Open(CancellationToken cancellationToken)
    {
        SafeFileHandle? handle = null;
        try
        {
            var rootPath = Path.GetFullPath(ModelRoot);
            var path = SourcePath(rootPath);
            if (OperatingSystem.IsWindows()) WorkspaceFile.ValidateWindowsPath(rootPath);
            using var root = OpenRoot(rootPath);
            if (root.IsInvalid) throw Rejected();
            handle = WorkspaceFile.Open(path, cancellationToken);

            // Handle-based check on the opened file, so any reparse point is rejected rather than only links.
            if (OperatingSystem.IsWindows() && File.GetAttributes(handle).HasFlag(FileAttributes.ReparsePoint)) throw Rejected();
            if (!IsBelow(OpenedPath(root), OpenedPath(handle)) || !WorkspaceFile.HasSingleLink(handle, cancellationToken)) throw Rejected();
            return new FileStream(handle, FileAccess.Read, bufferSize: 4096, isAsync: OperatingSystem.IsWindows());
        }
        catch (Exception exception)
        {
            handle?.Dispose();
            if (exception is IOException or UnauthorizedAccessException or ArgumentException or EntryPointNotFoundException or DllNotFoundException)
            {
                throw Rejected(exception);
            }

            throw;
        }
    }

    string SourcePath(string root)
    {
        try
        {
            var path = Path.GetFullPath(Source, root);
            if (OperatingSystem.IsWindows()) WorkspaceFile.ValidateWindowsPath(path);
            return IsBelow(root, path) ? path : throw Rejected();
        }
        catch (Exception exception) when (exception is ArgumentException or IOException) { throw Rejected(exception); }
    }

    static bool IsBelow(string root, string path)
    {
        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        return path.Length > prefix.Length && path.StartsWith(prefix, StringComparison.Ordinal);
    }

    static SafeFileHandle OpenRoot(string root)
    {
        if (OperatingSystem.IsWindows()) return OpenWindowsDirectory(root, 0, 3, 0, 3, 0x02000000, 0); // Backup semantics.
        if (OperatingSystem.IsMacOS()) return new(OpenUnix(root, 0x100000 | 0x1000000), ownsHandle: true); // O_DIRECTORY | O_CLOEXEC
        if (!OperatingSystem.IsLinux()) throw new IOException("Cannot verify the model folder on this platform.");

        var directory = RuntimeInformation.ProcessArchitecture is Architecture.Arm or Architecture.Arm64 ? 0x4000 : 0x10000;
        return new(OpenUnix(root, directory | 0x80000), ownsHandle: true);
    }

    static string OpenedPath(SafeFileHandle handle) =>
        (OperatingSystem.IsWindows() ? WindowsPath(handle) : UnixPath(handle)) ?? throw new IOException("Cannot determine the opened path.");

    static unsafe string? WindowsPath(SafeFileHandle handle)
    {
        Span<char> path = stackalloc char[32768];
        fixed (char* buffer = path)
        {
            var length = GetWindowsPath(handle, buffer, (uint)path.Length, 0);
            return length > 0 && length < path.Length ? new(path[..(int)length]) : null;
        }
    }

    static unsafe string? UnixPath(SafeFileHandle handle)
    {
        Span<byte> path = stackalloc byte[4096];
        fixed (byte* buffer = path)
        {
            var length = OperatingSystem.IsMacOS() ? GetMacPath(handle, buffer, path) : GetLinuxPath(handle, buffer, path.Length);
            return length > 0 && length < path.Length && path[0] == '/' ? _pathEncoding.GetString(path[..length]) : null;
        }
    }

    static unsafe int GetMacPath(SafeFileHandle handle, byte* buffer, ReadOnlySpan<byte> path)
    {
        const int getPath = 50; // F_GETPATH
        var result = RuntimeInformation.ProcessArchitecture == Architecture.Arm64
            ? FileControlArm64(handle, getPath, 0, 0, 0, 0, 0, 0, buffer)
            : FileControl(handle, getPath, buffer);
        return result == 0 ? path.IndexOf((byte)0) : -1;
    }

    static unsafe int GetLinuxPath(SafeFileHandle handle, byte* buffer, int size)
    {
        // The borrowed descriptor stays alive while its kernel path is read.
        var added = false;
        try
        {
            handle.DangerousAddRef(ref added);
            return (int)ReadLink($"/proc/self/fd/{handle.DangerousGetHandle()}", buffer, (nuint)size);
        }
        finally
        {
            if (added) handle.DangerousRelease();
        }
    }

    InvalidOperationException Rejected(Exception? inner = null) => new($"The legal terms file '{Source}' does not exist under '{ModelRoot}'", inner);

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("libc", EntryPoint = "open", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int OpenUnix(string path, int flags);

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("libc", EntryPoint = "readlink", StringMarshalling = StringMarshalling.Utf8)]
    private static unsafe partial nint ReadLink(string path, byte* buffer, nuint size);

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("libc", EntryPoint = "fcntl")]
    private static unsafe partial int FileControl(SafeFileHandle handle, int command, byte* buffer);

    // Apple's ARM64 variadic ABI passes the third argument on the stack.
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("libc", EntryPoint = "fcntl")]
    private static unsafe partial int FileControlArm64(SafeFileHandle handle, int command, nint pad2, nint pad3, nint pad4, nint pad5, nint pad6, nint pad7, byte* buffer);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle OpenWindowsDirectory(string path, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW")]
    private static unsafe partial uint GetWindowsPath(SafeFileHandle handle, char* buffer, uint length, uint flags);
}
