// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Environments;

internal static class EnvironmentStateDirectory
{
    internal enum Platform
    {
        Windows,
        MacOS,
        Other
    }

    internal static string For(string projectRoot) => For(
        projectRoot,
        Environment.GetEnvironmentVariable,
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        CurrentPlatform());

    internal static string For(string projectRoot, Func<string, string?> variable, string home, string localAppData, Platform platform)
    {
        var state = variable("XDG_STATE_HOME");
        if (state is null || !Path.IsPathFullyQualified(state))
        {
            state = platform switch
            {
                Platform.Windows => localAppData,
                Platform.MacOS => Path.Combine(home, "Library", "Application Support"),
                _ => Path.Combine(home, ".local", "state")
            };
        }

        if (!Path.IsPathFullyQualified(state))
        {
            throw new EnvironmentException("Could not locate the user state directory. Set XDG_STATE_HOME to an absolute path.");
        }

        state = Path.GetFullPath(state);
        if (state.Split(Path.DirectorySeparatorChar).Contains(".cratis", StringComparer.OrdinalIgnoreCase))
        {
            throw new EnvironmentException("Environment state must be outside .cratis. Set XDG_STATE_HOME to an absolute user state directory.");
        }

        var root = Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(root));
        return Path.Combine(state, "cratis", Convert.ToHexStringLower(hash.AsSpan(0, 8)));
    }

    internal static void EnsureCreated(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(path);
        }
        else
        {
            Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    static Platform CurrentPlatform()
    {
        if (OperatingSystem.IsWindows())
        {
            return Platform.Windows;
        }

        return OperatingSystem.IsMacOS() ? Platform.MacOS : Platform.Other;
    }
}
