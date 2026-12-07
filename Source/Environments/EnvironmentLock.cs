// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments;

internal sealed class EnvironmentLock : IDisposable
{
    readonly FileStream _stream;

    EnvironmentLock(FileStream stream) => _stream = stream;

    /// <summary>
    /// Releases the lock without unlinking the file, so commands cannot lock different file handles.
    /// </summary>
    public void Dispose() => _stream.Dispose();

    internal static EnvironmentLock Acquire(string stateDirectory)
    {
        try
        {
            EnvironmentStateDirectory.EnsureCreated(stateDirectory);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            throw new EnvironmentException($"Cannot write state directory '{stateDirectory}'.", exception);
        }

        var options = new FileStreamOptions { Access = FileAccess.ReadWrite, Mode = FileMode.OpenOrCreate, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        try
        {
            return new(new FileStream(Path.Combine(stateDirectory, "environments.lock"), options));
        }
        catch (IOException)
        {
            throw new EnvironmentException("Another cratis command is changing this project's environments. Wait for it to finish, then run again.");
        }
    }
}
