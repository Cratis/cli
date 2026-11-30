// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using NuGet.Versioning;

namespace Cratis.Cli;

/// <summary>
/// Represents the update strategy for the current CLI installation.
/// </summary>
public enum CliUpdateStrategy
{
    /// <summary>
    /// Update by running <c language="csharp">dotnet tool update -g Cratis.Cli</c>.
    /// </summary>
    DotNetTool,

    /// <summary>
    /// Update by running <c language="csharp">brew upgrade cratis</c>.
    /// </summary>
    Homebrew,

    /// <summary>
    /// Provide installation guidance for the Linux native binary.
    /// </summary>
    ManualLinux,

    /// <summary>
    /// Update manually using the installation mechanism used by the user.
    /// </summary>
    Manual
}

/// <summary>
/// Provides update-strategy detection and update-related command guidance.
/// </summary>
public static class CliUpdate
{
#if CRATIS_NATIVE
    const bool IsNativeBuild = true;
#else
    const bool IsNativeBuild = false;
#endif

    const string PackageId = "Cratis.Cli";
    const string OfficialToolFeed = "https://api.nuget.org/v3/index.json";

    /// <summary>
    /// Detects how this CLI instance should be updated.
    /// </summary>
    /// <returns>The update strategy.</returns>
    public static CliUpdateStrategy DetectStrategy()
    {
        var processPath = GetEffectiveProcessPath();
        var baseDirectory = AppContext.BaseDirectory;
        return DetectStrategy(
            processPath,
            baseDirectory,
            IsNativeBuild,
            OperatingSystem.IsMacOS(),
            OperatingSystem.IsLinux());
    }

    /// <summary>
    /// Creates process launch settings that should run before the main update command.
    /// </summary>
    /// <param name="strategy">The detected update strategy.</param>
    /// <param name="targetVersion">Optional target version.</param>
    /// <returns>A process start info for supported auto-update paths, otherwise null.</returns>
    public static ProcessStartInfo? CreatePreUpdateProcessStartInfo(CliUpdateStrategy strategy, string? targetVersion = null)
    {
        if (strategy != CliUpdateStrategy.Homebrew || !string.IsNullOrWhiteSpace(targetVersion))
        {
            return null;
        }

        return new ProcessStartInfo
        {
            FileName = "brew",
            Arguments = "update",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
    }

    /// <summary>
    /// Gets manual update guidance for non-automatic update strategies.
    /// </summary>
    /// <param name="strategy">The detected strategy.</param>
    /// <returns>Manual guidance text, or null when auto-update is supported.</returns>
    public static string? GetManualUpdateInstructions(CliUpdateStrategy strategy) =>
        strategy switch
        {
            CliUpdateStrategy.ManualLinux => "Manual update (Linux): install the official .NET global tool from https://www.nuget.org/packages/Cratis.Cli.",
            CliUpdateStrategy.Manual => "This installation method cannot be auto-updated by the CLI. Please upgrade using the same method you used to install it.",
            _ => null
        };

    /// <summary>
    /// Queries the actually installed CLI version after an update has run, using the package
    /// manager itself as the source of truth rather than a pre-update availability check.
    /// </summary>
    /// <param name="strategy">The detected update strategy.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The installed version if it could be determined, otherwise null.</returns>
    public static Task<string?> GetInstalledVersion(CliUpdateStrategy strategy, CancellationToken cancellationToken = default) =>
        strategy == CliUpdateStrategy.DotNetTool
            ? InPrivateDirectory(directory => QueryInstalledVersion(strategy, directory, cancellationToken))
            : QueryInstalledVersion(strategy, string.Empty, cancellationToken);

    /// <summary>
    /// Gets update hint text for interactive output when a newer version is available.
    /// </summary>
    /// <param name="strategy">The detected strategy.</param>
    /// <param name="currentVersion">Current version.</param>
    /// <param name="latestVersion">Latest available version.</param>
    /// <returns>A user-facing hint message.</returns>
    public static string GetUpdateHint(CliUpdateStrategy strategy, string currentVersion, string latestVersion)
    {
        var baseMessage = $"Update available: {currentVersion} -> {latestVersion}";
        return strategy switch
        {
            CliUpdateStrategy.ManualLinux => $"{baseMessage} — manual update required (see 'cratis update' for installation guidance)",
            CliUpdateStrategy.Manual => $"{baseMessage} — manual update required (use your original installation method)",
            _ => $"{baseMessage} — run 'cratis update'"
        };
    }

    internal static ProcessStartInfo? CreateHomebrewUpdateProcessStartInfo(string? targetVersion) =>
        string.IsNullOrWhiteSpace(targetVersion)
            ? new ProcessStartInfo
            {
                FileName = "brew",
                ArgumentList = { "upgrade", "cratis/cratis/cratis" },
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
            : null;

    internal static async Task<int?> RunDotNetToolUpdate(string? targetVersion, Func<ProcessStartInfo, Task<int?>> run)
    {
        SemanticVersion? version = null;
        if (targetVersion is not null && !SemanticVersion.TryParse(targetVersion, out version))
        {
            return ExitCodes.ValidationError;
        }

        return await InPrivateDirectory(async directory =>
        {
            var config = Path.Combine(directory, "NuGet.Config");
            await File.WriteAllTextAsync(
                config,
                "<configuration><packageSources><clear />" +
                $"<add key=\"nuget.org\" value=\"{OfficialToolFeed}\" />" +
                "</packageSources></configuration>");
            var startInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                WorkingDirectory = directory,
                ArgumentList = { "tool", "update", "-g", PackageId, "--configfile", config, "--no-http-cache" },
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            startInfo.Environment["DOTNET_NUGET_SIGNATURE_VERIFICATION"] = "true";
            if (version is not null)
            {
                startInfo.ArgumentList.Add("--version");
                startInfo.ArgumentList.Add(version.ToFullString());
            }

            return await run(startInfo);
        });
    }

    internal static string? GetInstallAnchor(CliUpdateStrategy strategy) => strategy switch
    {
        CliUpdateStrategy.DotNetTool => Environment.GetEnvironmentVariable("DOTNET_CLI_HOME") ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        CliUpdateStrategy.Homebrew => GetEffectiveProcessPath(),
        _ => null
    };

    internal static Task<bool> RunReleaseNotes(
        CliUpdateStrategy strategy,
        string? installAnchor,
        string? installedVersion,
        string previousVersion,
        string format,
        bool yes,
        Func<ProcessStartInfo, Task<bool>> run)
    {
        var executable = GetInstalledExecutable(strategy, installAnchor, installedVersion);
        if (executable is null)
        {
            return Task.FromResult(false);
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = executable.FullName,
            WorkingDirectory = executable.DirectoryName,
            UseShellExecute = false,
            ArgumentList = { "release-notes", "--since", previousVersion, "--output", format }
        };
        if (yes)
        {
            startInfo.ArgumentList.Add("--yes");
        }

        return run(startInfo);
    }

    internal static CliUpdateStrategy DetectStrategy(
        string? processPath,
        string? baseDirectory,
        bool isNativeBuild,
        bool isMacOS,
        bool isLinux)
    {
        if (IsDotNetToolPath(processPath) || IsDotNetToolPath(baseDirectory))
        {
            return CliUpdateStrategy.DotNetTool;
        }

        if (!isNativeBuild)
        {
            return CliUpdateStrategy.DotNetTool;
        }

        if (isMacOS && IsHomebrewPath(processPath))
        {
            return CliUpdateStrategy.Homebrew;
        }

        if (isLinux)
        {
            return CliUpdateStrategy.ManualLinux;
        }

        return CliUpdateStrategy.Manual;
    }

    internal static string? ParseDotNetToolListVersion(string stdout)
    {
        foreach (var line in stdout.Split('\n'))
        {
            var columns = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (columns.Length >= 2 && string.Equals(columns[0], PackageId, StringComparison.OrdinalIgnoreCase))
            {
                return columns[1];
            }
        }

        return null;
    }

    internal static string? ParseBrewListVersion(string stdout)
    {
        var columns = stdout.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        // "brew list --versions" can list more than one installed version; the last column is the newest.
        return columns.Length >= 2 ? columns[^1].Trim() : null;
    }

    static async Task<string?> QueryInstalledVersion(CliUpdateStrategy strategy, string workingDirectory, CancellationToken cancellationToken)
    {
        var startInfo = strategy switch
        {
            CliUpdateStrategy.DotNetTool => new ProcessStartInfo
            {
                FileName = "dotnet",
                WorkingDirectory = workingDirectory,
                ArgumentList = { "tool", "list", "-g" },
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            },
            CliUpdateStrategy.Homebrew => new ProcessStartInfo
            {
                FileName = "brew",
                Arguments = "list --versions cratis",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            },
            _ => null
        };

        if (startInfo is null)
        {
            return null;
        }

        try
        {
            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return null;
            }

            var stdout = await process.StandardOutput.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode != 0)
            {
                return null;
            }

            return strategy == CliUpdateStrategy.DotNetTool
                ? ParseDotNetToolListVersion(stdout)
                : ParseBrewListVersion(stdout);
        }
        catch
        {
            return null;
        }
    }

    static async Task<TResult> InPrivateDirectory<TResult>(Func<string, Task<TResult>> action)
    {
        var staging = Directory.CreateTempSubdirectory("cratis-update-");
        try
        {
            return await action(staging.FullName);
        }
        finally
        {
            staging.Delete(recursive: true);
        }
    }

    static FileInfo? GetInstalledExecutable(CliUpdateStrategy strategy, string? installAnchor, string? installedVersion)
    {
        if (string.IsNullOrEmpty(installAnchor) || !Path.IsPathFullyQualified(installAnchor) || string.IsNullOrEmpty(installedVersion))
        {
            return null;
        }

        var directory = strategy switch
        {
            CliUpdateStrategy.DotNetTool => Path.Combine(installAnchor, ".dotnet", "tools"),
            CliUpdateStrategy.Homebrew => GetHomebrewBinDirectory(installAnchor, installedVersion),
            _ => null
        };
        return directory is not null && IsInstalledDirectory(directory) ? FindInstalledShim(directory) : null;
    }

    static string? GetHomebrewBinDirectory(string runningExecutable, string installedVersion)
    {
        // Homebrew keeps each installed version in its own keg. Use the Cellar that supplied this process.
        var runningBin = Directory.GetParent(runningExecutable);
        var formula = runningBin?.Parent?.Parent;
        if (runningBin?.Name != "bin" || formula?.Name != "cratis" || formula.Parent?.Name != "Cellar" ||
            string.Equals(installedVersion, ".", StringComparison.Ordinal) ||
            string.Equals(installedVersion, "..", StringComparison.Ordinal) || Path.GetFileName(installedVersion) != installedVersion)
        {
            return null;
        }

        return Path.Combine(formula.FullName, installedVersion, "bin");
    }

    static FileInfo? FindInstalledShim(string directory)
    {
        var executable = new FileInfo(Path.Combine(directory, OperatingSystem.IsWindows() ? "cratis.exe" : "cratis"));
        return executable.Exists && !executable.Attributes.HasFlag(FileAttributes.ReparsePoint) ? executable : null;
    }

    static bool IsInstalledDirectory(string path)
    {
        var directory = new DirectoryInfo(path);
        return IsRealDirectory(directory) && IsRealDirectory(directory.Parent);
    }

    static bool IsRealDirectory(DirectoryInfo? directory) =>
        directory is { Exists: true } && !directory.Attributes.HasFlag(FileAttributes.ReparsePoint);

    static bool IsDotNetToolPath(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        (path.Contains(".dotnet/tools", StringComparison.OrdinalIgnoreCase) ||
         path.Contains(".dotnet\\tools", StringComparison.OrdinalIgnoreCase));

    static bool IsHomebrewPath(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        (path.Contains("/Cellar/cratis/", StringComparison.OrdinalIgnoreCase) ||
         path.Contains("/Homebrew/Cellar/cratis/", StringComparison.OrdinalIgnoreCase));

    static string? GetEffectiveProcessPath()
    {
        var path = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(path))
        {
            return path;
        }

        var currentPath = path;
        for (var i = 0; i < 8; i++)
        {
            try
            {
                var linkTarget = File.ResolveLinkTarget(currentPath, false);
                if (linkTarget is null)
                {
                    return currentPath;
                }

                currentPath = linkTarget.FullName;
            }
            catch
            {
                return currentPath;
            }
        }

        return currentPath;
    }
}
