// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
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
    const string HomebrewFormula = "cratis/cratis/cratis";
    const UnixFileMode PrivateDirectoryMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    static string ShimName => OperatingSystem.IsWindows() ? "cratis.exe" : "cratis";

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
    public static ProcessStartInfo? CreatePreUpdateProcessStartInfo(CliUpdateStrategy strategy, string? targetVersion = null) =>
        strategy == CliUpdateStrategy.Homebrew && string.IsNullOrWhiteSpace(targetVersion)
            ? CreatePackageManagerProcess(strategy, "update")
            : null;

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
        GetInstalledVersion(strategy, GetInstallAnchor(strategy), cancellationToken);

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

    internal static ProcessStartInfo? CreateHomebrewUpdateProcessStartInfo() =>
        CreatePackageManagerProcess(CliUpdateStrategy.Homebrew, "upgrade", HomebrewFormula);

    internal static async Task<int?> RunDotNetToolUpdate(string? targetVersion, string? installHome, Func<ProcessStartInfo, Task<int?>> run)
    {
        NuGetVersion? version = null;
        if (targetVersion is not null && !NuGetVersion.TryParse(targetVersion, out version))
        {
            return ExitCodes.ValidationError;
        }

        var startInfo = CreatePackageManagerProcess(CliUpdateStrategy.DotNetTool, "tool", "update", "-g", PackageId);
        if (!SetToolHome(startInfo, installHome))
        {
            return ExitCodes.NotFound;
        }

        return await InPrivateDirectory(async directory =>
        {
            // Source mapping also excludes feeds supplied by NuGet machine defaults.
            var config = Path.Combine(directory, "NuGet.Config");
            await File.WriteAllTextAsync(
                config,
                "<configuration><packageSources><clear />" +
                $"<add key=\"nuget.org\" value=\"{OfficialToolFeed}\" />" +
                "</packageSources><packageSourceMapping><clear />" +
                "<packageSource key=\"nuget.org\"><package pattern=\"*\" /></packageSource>" +
                "</packageSourceMapping></configuration>");
            startInfo.WorkingDirectory = directory;
            startInfo.ArgumentList.Add("--configfile");
            startInfo.ArgumentList.Add(config);
            startInfo.ArgumentList.Add("--no-http-cache");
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
        CliUpdateStrategy.DotNetTool => GetGlobalToolsHome(GetEffectiveProcessPath()),
        CliUpdateStrategy.Homebrew => GetEffectiveProcessPath(),
        _ => null
    };

    internal static string? GetGlobalToolsHome(string? runningExecutable)
    {
        if (runningExecutable is null || !Path.IsPathFullyQualified(runningExecutable))
        {
            return null;
        }

        var tools = Directory.GetParent(runningExecutable);
        var dotnet = tools?.Parent;
        if (tools?.Name != "tools" || dotnet?.Name != ".dotnet" || !IsInstalledDirectory(tools.FullName))
        {
            return null;
        }

        var shim = FindInstalledShim(tools.FullName);
        return shim is not null && PathsEqual(shim.FullName, runningExecutable) ? dotnet.Parent?.FullName : null;
    }

    internal static Task<string?> GetInstalledVersion(CliUpdateStrategy strategy, string? installAnchor, CancellationToken cancellationToken) =>
        GetInstalledVersion(strategy, installAnchor, ReadInstalledVersionOutput, cancellationToken);

    internal static async Task<string?> GetInstalledVersion(
        CliUpdateStrategy strategy,
        string? installAnchor,
        Func<ProcessStartInfo, CancellationToken, Task<string?>> readOutput,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (strategy == CliUpdateStrategy.DotNetTool)
            {
                var startInfo = CreatePackageManagerProcess(strategy, "tool", "list", "-g");
                if (!SetToolHome(startInfo, installAnchor))
                {
                    return null;
                }

                return await InPrivateDirectory(async directory =>
                {
                    startInfo.WorkingDirectory = directory;
                    var output = await readOutput(startInfo, cancellationToken);
                    return output is null ? null : ParseDotNetToolListVersion(output);
                });
            }

            if (strategy == CliUpdateStrategy.Homebrew && CreatePackageManagerProcess(strategy, "list", "--versions", HomebrewFormula) is { } brew)
            {
                var output = await readOutput(brew, cancellationToken);
                return output is null ? null : ParseBrewListVersion(output);
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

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

    static ProcessStartInfo? CreatePackageManagerProcess(CliUpdateStrategy strategy, params string[] arguments)
    {
        var dotnet = strategy == CliUpdateStrategy.DotNetTool;
        var name = dotnet ? "dotnet" : "brew";
        var executable = ResolveExecutable(name, dotnet ? Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") : null);
        if (executable is null)
        {
            return null;
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }

    static string? ResolveExecutable(string name, string? preferred)
    {
        var currentDirectory = PhysicalDirectory(Directory.GetCurrentDirectory());
        var host = FindRootedExecutable(preferred, currentDirectory);
        return host ?? FindExecutableOnPath(name, currentDirectory);
    }

    static string? FindExecutableOnPath(string name, string currentDirectory)
    {
        var executable = OperatingSystem.IsWindows() ? name + ".exe" : name;
        foreach (var entry in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator))
        {
            if (Path.IsPathFullyQualified(entry) && FindExecutable(Path.Combine(entry, executable), currentDirectory) is { } candidate)
            {
                return candidate;
            }
        }

        return null;
    }

    static string? FindRootedExecutable(string? path, string currentDirectory) =>
        path is not null && Path.IsPathFullyQualified(path) ? FindExecutable(path, currentDirectory) : null;

    static string? FindExecutable(string path, string currentDirectory)
    {
        try
        {
            var executable = new FileInfo(path);
            if (!IsOutsideCurrentDirectory(executable, currentDirectory))
            {
                return null;
            }

            var target = (FileInfo?)executable.ResolveLinkTarget(returnFinalTarget: true) ?? executable;
            if (!IsOutsideCurrentDirectory(target, currentDirectory) || !CanExecute(target.FullName))
            {
                return null;
            }

            return executable.FullName;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    static bool IsOutsideCurrentDirectory(FileInfo executable, string currentDirectory) =>
        executable.Exists && executable.DirectoryName is { } directory && !PathsEqual(PhysicalDirectory(directory), currentDirectory);

    static string PhysicalDirectory(string path)
    {
        var directory = new DirectoryInfo(path);
        if (directory.Parent is not { } parent)
        {
            return directory.FullName;
        }

        var physical = new DirectoryInfo(Path.Combine(PhysicalDirectory(parent.FullName), directory.Name));
        return physical.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? physical.FullName;
    }

    static bool PathsEqual(string first, string second) =>
        string.Equals(Path.GetRelativePath(first, second), ".", StringComparison.Ordinal);

    static bool CanExecute(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return true;
        }

        var mode = File.GetUnixFileMode(path);
        return mode.HasFlag(UnixFileMode.UserExecute) || mode.HasFlag(UnixFileMode.GroupExecute) || mode.HasFlag(UnixFileMode.OtherExecute);
    }

    static bool SetToolHome([NotNullWhen(true)] ProcessStartInfo? startInfo, string? installHome)
    {
        if (startInfo is null || installHome is null || !Path.IsPathFullyQualified(installHome))
        {
            return false;
        }

        startInfo.Environment["DOTNET_CLI_HOME"] = installHome;
        return true;
    }

    static async Task<string?> ReadInstalledVersionOutput(ProcessStartInfo startInfo, CancellationToken cancellationToken)
    {
        using var process = Process.Start(startInfo);
        if (process is null)
        {
            return null;
        }

        var stdout = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        return process.ExitCode == 0 ? stdout : null;
    }

    static async Task<TResult> InPrivateDirectory<TResult>(Func<string, Task<TResult>> action)
    {
        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        if (!Path.IsPathFullyQualified(localData))
        {
            throw new IOException("Could not locate the local application data directory.");
        }

        var root = CreatePrivateDirectory(Path.Combine(localData, "Cratis"));
        if (!IsRealDirectory(root) || IsWritableByOthers(root.FullName))
        {
            throw new IOException("The CLI staging location must be a private directory.");
        }

        var staging = CreatePrivateDirectory(Path.Combine(root.FullName, $"update-{Guid.NewGuid():N}"));
        try
        {
            // An empty global.json stops SDK discovery from searching parent directories.
            await File.WriteAllTextAsync(Path.Combine(staging.FullName, "global.json"), "{}");
            return await action(staging.FullName);
        }
        finally
        {
            try
            {
                staging.Delete(recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Cleanup is best-effort and must not replace the update result.
            }
        }
    }

    static DirectoryInfo CreatePrivateDirectory(string path) => OperatingSystem.IsWindows()
        ? Directory.CreateDirectory(path)
        : Directory.CreateDirectory(path, PrivateDirectoryMode);

    static bool IsWritableByOthers(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return false;
        }

        var mode = File.GetUnixFileMode(path);
        return mode.HasFlag(UnixFileMode.GroupWrite) || mode.HasFlag(UnixFileMode.OtherWrite);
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
        var executable = new FileInfo(Path.Combine(directory, ShimName));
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
