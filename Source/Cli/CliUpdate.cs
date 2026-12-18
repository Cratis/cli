// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Cratis.Templating;
using Cratis.Templating.PostActions;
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
    Manual,

    /// <summary>
    /// Installed by WinGet; update with 'winget upgrade --id Cratis.Cli'.
    /// </summary>
    Winget,

    /// <summary>
    /// Installed by Chocolatey; update with 'choco upgrade cratis'.
    /// </summary>
    Chocolatey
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
    const string WingetPackageId = "Cratis.Cli";
    const string ChocolateyPackageId = "cratis";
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
            OperatingSystem.IsLinux(),
            OperatingSystem.IsWindows(),
            Environment.GetEnvironmentVariable("ChocolateyInstall"));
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
        GetManualUpdateInstructions(strategy, null);

    /// <summary>
    /// Gets manual update guidance for non-automatic update strategies.
    /// </summary>
    /// <param name="strategy">The detected strategy.</param>
    /// <param name="targetVersion">The requested version, or null to update to the latest version.</param>
    /// <returns>Manual guidance text, or null when auto-update is supported.</returns>
    public static string? GetManualUpdateInstructions(CliUpdateStrategy strategy, string? targetVersion) =>
        strategy switch
        {
            CliUpdateStrategy.ManualLinux => "Manual update (Linux): install the official .NET global tool from https://www.nuget.org/packages/Cratis.Cli.",
            CliUpdateStrategy.Manual => "This installation method cannot be auto-updated by the CLI. Please upgrade using the same method you used to install it.",
            CliUpdateStrategy.Winget => $"Installed with WinGet. Update with: winget upgrade --id {WingetPackageId} --exact --source winget{VersionArgument(targetVersion)}",
            CliUpdateStrategy.Chocolatey => $"Installed with Chocolatey. Update from an elevated terminal with: choco upgrade {ChocolateyPackageId} -y{VersionArgument(targetVersion)}",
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
            CliUpdateStrategy.Winget => $"{baseMessage} — run 'winget upgrade --id {WingetPackageId} --exact'",
            CliUpdateStrategy.Chocolatey => $"{baseMessage} — run 'choco upgrade {ChocolateyPackageId} -y' from an elevated terminal",
            _ => $"{baseMessage} — run 'cratis update'"
        };
    }

    internal static ProcessStartInfo? CreateHomebrewUpdateProcessStartInfo() =>
        CreatePackageManagerProcess(CliUpdateStrategy.Homebrew, "upgrade", HomebrewFormula);

    internal static async Task<int?> RunDotNetToolUpdate(
        string? targetVersion,
        string? installHome,
        Func<ProcessStartInfo, Task<int?>> run,
        string? localApplicationData = null)
    {
        NuGetVersion? version = null;
        if (targetVersion is not null && !NuGetVersion.TryParse(targetVersion, out version))
        {
            return ExitCodes.ValidationError;
        }

        if (installHome is null)
        {
            return ExitCodes.NotFound;
        }

        var startInfo = CreatePackageManagerProcess(CliUpdateStrategy.DotNetTool, "tool", "update", "-g", PackageId);
        if (!SetToolHome(startInfo, installHome))
        {
            return ExitCodes.NotFound;
        }

        return await InPrivateDirectory(
            directory =>
            {
                startInfo.WorkingDirectory = directory;
                startInfo.ArgumentList.Add("--configfile");
                startInfo.ArgumentList.Add(Path.Combine(directory, "NuGet.Config"));
                startInfo.ArgumentList.Add("--no-http-cache");
                startInfo.Environment["DOTNET_NUGET_SIGNATURE_VERIFICATION"] = "true";
                if (version is not null)
                {
                    startInfo.ArgumentList.Add("--version");
                    startInfo.ArgumentList.Add(version.ToFullString());
                }

                return run(startInfo);
            },
            WritePackageConfig,
            localApplicationData);
    }

    internal static string? GetInstallAnchor(CliUpdateStrategy strategy) => strategy switch
    {
        CliUpdateStrategy.DotNetTool => GetGlobalToolsHome(Environment.ProcessPath),
        CliUpdateStrategy.Homebrew => GetEffectiveProcessPath(),
        _ => null
    };

    internal static string? GetGlobalToolsHome(string? runningExecutable, string? userProfile = null)
    {
        if (runningExecutable is null || !Path.IsPathFullyQualified(runningExecutable))
        {
            return null;
        }

        try
        {
            var running = new FileInfo(runningExecutable);
            if (!IsRealFile(running) || running.Directory is not { } directory)
            {
                return null;
            }

            var physicalExecutable = Path.Combine(PhysicalDirectory(directory.FullName), running.Name);

            // The OS may report the physical executable path, omitting the user's .dotnet link.
            return MatchGlobalToolHome(GetHomeFromToolsDirectory(directory), physicalExecutable) ??
                MatchGlobalToolHome(userProfile ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), physicalExecutable);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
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
        catch (Exception exception) when (exception is not OperationCanceledException)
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
        bool isLinux,
        bool isWindows = false,
        string? chocolateyInstall = null)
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

        if (isWindows)
        {
            var winget = IsWingetPath(processPath);
            var choco = IsChocolateyPath(processPath, chocolateyInstall);
            return (winget, choco) switch
            {
                (true, false) => CliUpdateStrategy.Winget,
                (false, true) => CliUpdateStrategy.Chocolatey,
                _ => CliUpdateStrategy.Manual
            };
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

    static string PhysicalDirectory(string path, int linksRemaining = 40)
    {
        var directory = new DirectoryInfo(path);
        if (directory.Parent is not { } parent)
        {
            return directory.FullName;
        }

        var physical = new DirectoryInfo(Path.Combine(PhysicalDirectory(parent.FullName, linksRemaining), directory.Name));
        var target = physical.ResolveLinkTarget(returnFinalTarget: true);
        if (target is null)
        {
            return physical.FullName;
        }

        return linksRemaining > 0
            ? PhysicalDirectory(target.FullName, linksRemaining - 1)
            : throw new IOException("Could not resolve the directory path.");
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
        var completed = await ChildProcess.Run(startInfo, cancellationToken);
        return completed is { ExitCode: 0 } ? completed.Output : null;
    }

    static Task WritePackageConfig(string directory)
    {
        // Source mapping also excludes feeds supplied by NuGet machine defaults.
        return File.WriteAllTextAsync(
            Path.Combine(directory, "NuGet.Config"),
            "<configuration><packageSources><clear />" +
            $"<add key=\"nuget.org\" value=\"{OfficialToolFeed}\" />" +
            "</packageSources><packageSourceMapping><clear />" +
            "<packageSource key=\"nuget.org\"><package pattern=\"*\" /></packageSource>" +
            "</packageSourceMapping></configuration>");
    }

    static async Task<TResult> InPrivateDirectory<TResult>(
        Func<string, Task<TResult>> action,
        Func<string, Task>? prepare = null,
        string? localApplicationData = null)
    {
        var rootPath = Path.Combine(nameof(Environment.SpecialFolder.LocalApplicationData), "Cratis");
        DirectoryInfo? staging = null;
        var prepared = false;
        try
        {
            localApplicationData ??= Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
            if (!Path.IsPathFullyQualified(localApplicationData))
            {
                throw new IOException("Could not locate the local application data directory.");
            }

            rootPath = Path.Combine(localApplicationData, "Cratis");
            staging = CreateStagingDirectory(rootPath);

            // An empty global.json stops SDK discovery from searching parent directories.
            await File.WriteAllTextAsync(Path.Combine(staging.FullName, "global.json"), "{}");
            if (prepare is not null)
            {
                await prepare(staging.FullName);
            }

            prepared = true;
            return await action(staging.FullName);
        }
        catch (Exception exception) when (!prepared && (exception is IOException or UnauthorizedAccessException))
        {
            throw new UpdateStagingException(rootPath, exception);
        }
        finally
        {
            try
            {
                staging?.Delete(recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Cleanup is best-effort and must not replace the update result.
            }
        }
    }

    static DirectoryInfo CreateStagingDirectory(string rootPath)
    {
        var root = CreatePrivateDirectory(rootPath);
        if (!IsRealDirectory(root) || IsWritableByOthers(root.FullName))
        {
            throw new IOException("The CLI staging location must be a private directory.");
        }

        return CreatePrivateDirectory(Path.Combine(root.FullName, $"update-{Guid.NewGuid():N}"));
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

    static string? GetHomeFromToolsDirectory(DirectoryInfo directory)
    {
        var dotnet = directory.Parent;
        return string.Equals(directory.Name, "tools", StringComparison.Ordinal) && string.Equals(dotnet?.Name, ".dotnet", StringComparison.Ordinal)
            ? dotnet?.Parent?.FullName
            : null;
    }

    static string? MatchGlobalToolHome(string? home, string physicalExecutable)
    {
        if (home is null || !Path.IsPathFullyQualified(home))
        {
            return null;
        }

        var tools = Path.Combine(home, ".dotnet", "tools");
        var shim = FindInstalledShim(tools);
        return shim is not null && PathsEqual(Path.Combine(PhysicalDirectory(tools), shim.Name), physicalExecutable) ? home : null;
    }

    static FileInfo? FindInstalledShim(string directory)
    {
        var executable = new FileInfo(Path.Combine(directory, ShimName));
        return IsRealFile(executable) ? executable : null;
    }

    static bool IsRealFile(FileInfo file) => file.Exists && !FileSystemLinks.IsLink(file);

    static bool IsInstalledDirectory(string path)
    {
        var directory = new DirectoryInfo(path);
        return IsRealDirectory(directory) && IsRealDirectory(directory.Parent);
    }

    static bool IsRealDirectory(DirectoryInfo? directory) =>
        directory is { Exists: true } && !FileSystemLinks.IsLink(directory);

    static bool IsDotNetToolPath(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        (path.Contains(".dotnet/tools", StringComparison.OrdinalIgnoreCase) ||
         path.Contains(".dotnet\\tools", StringComparison.OrdinalIgnoreCase));

    static bool IsHomebrewPath(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        (path.Contains("/Cellar/cratis/", StringComparison.OrdinalIgnoreCase) ||
         path.Contains("/Homebrew/Cellar/cratis/", StringComparison.OrdinalIgnoreCase));

    static bool IsWingetPath(string? path) =>
        path?.Replace('/', '\\').Contains($@"\WinGet\Packages\{WingetPackageId}_", StringComparison.OrdinalIgnoreCase) == true;

    static bool IsChocolateyPath(string? path, string? chocolateyInstall)
    {
        if (path is null)
        {
            return false;
        }

        var normalizedPath = path.Replace('/', '\\');
        var packageDirectory = $@"\lib\{ChocolateyPackageId}\";
        if (string.IsNullOrEmpty(chocolateyInstall))
        {
            return normalizedPath.Contains($@"\chocolatey{packageDirectory}", StringComparison.OrdinalIgnoreCase);
        }

        var installRoot = chocolateyInstall.Replace('/', '\\').TrimEnd('\\');
        return normalizedPath.StartsWith(installRoot + packageDirectory, StringComparison.OrdinalIgnoreCase);
    }

    static string VersionArgument(string? version) =>
        version is null ? string.Empty : $" --version {NuGetVersion.Parse(version).ToNormalizedString()}";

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

internal sealed class UpdateStagingException(string directory, Exception innerException)
    : IOException("Could not prepare the CLI update directory.", innerException)
{
    public string Directory { get; } = directory;
}
