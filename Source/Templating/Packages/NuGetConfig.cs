// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Templating.Packages;

/// <summary>
/// One NuGet feed, with optional credentials resolved from the configuration and the environment.
/// </summary>
/// <param name="Name">The feed name.</param>
/// <param name="Url">The feed source URL.</param>
/// <param name="Username">The resolved username, when configured.</param>
/// <param name="Password">The resolved password or clear-text password, when configured.</param>
public record NuGetFeed(string Name, string Url, string? Username = null, string? Password = null);

/// <summary>
/// Discovers and parses machine-level, user-level and repository-level NuGet configuration.
/// A repository config or an unverifiable config search path disables credentials for all feeds.
/// Otherwise only a trusted file that supplies both the effective HTTPS source and its credentials
/// can use <c language="csharp">%ENV%</c> expansion.
/// </summary>
public static partial class NuGetConfig
{
    [System.Text.RegularExpressions.GeneratedRegex("%(?<name>[^%]+)%", System.Text.RegularExpressions.RegexOptions.None, 2000)]
    private static partial System.Text.RegularExpressions.Regex PlaceholderRegex { get; }

    /// <summary>
    /// Discovers the effective feeds for a working directory: repository config walking up from it,
    /// then the user config, then machine config; nuget.org when no sources are configured or cleared.
    /// </summary>
    /// <param name="workingDirectory">The directory to resolve configuration for.</param>
    /// <returns>The effective feed list, in configuration order.</returns>
    public static IReadOnlyList<NuGetFeed> DiscoverFeeds(string workingDirectory) => DiscoverFeeds(
        workingDirectory,
        UserConfigPaths(
            OperatingSystem.IsWindows(),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),
        OperatingSystem.IsWindows() ? null : "/etc/nuget/NuGet.Config",
        OperatingSystem.IsWindows() ? null : Environment.GetEnvironmentVariable("PWD"),
        CredentialWarning.Default);

    /// <summary>
    /// Parses anonymous feeds from a single configuration file without establishing trust.
    /// </summary>
    /// <param name="path">The configuration file path.</param>
    /// <returns>The configured feeds that are not disabled.</returns>
    public static IReadOnlyList<NuGetFeed> ParseFeeds(string path) =>
        EffectiveFeeds(new([new(path, NuGetConfigPaths.ConfigLevel.Repository)], NuGetConfigPaths.CredentialBlock.None), useDefault: false);

    /// <summary>
    /// Gets the user-level config locations, highest precedence first. Windows uses
    /// <c language="text">%APPDATA%\NuGet\NuGet.Config</c>; the profile <c language="text">.nuget</c> path, which earlier versions read on
    /// every OS, stays as a lower-precedence fallback there.
    /// </summary>
    /// <param name="isWindows">Whether the platform is Windows.</param>
    /// <param name="applicationData">The roaming application data folder.</param>
    /// <param name="userProfile">The user profile folder.</param>
    /// <returns>The user config paths.</returns>
    internal static IReadOnlyList<string> UserConfigPaths(bool isWindows, string applicationData, string userProfile)
    {
        var profileConfig = Path.Combine(userProfile, ".nuget", "NuGet", "NuGet.Config");
        return isWindows && applicationData.Length > 0
            ? [Path.Combine(applicationData, "NuGet", "NuGet.Config"), profileConfig]
            : [profileConfig];
    }

    internal static IReadOnlyList<NuGetFeed> DiscoverFeeds(string workingDirectory, string userConfig, string? machineConfig = null, string? shellWorkingDirectory = null, CredentialWarning? warning = null) =>
        DiscoverFeeds(workingDirectory, [userConfig], machineConfig, shellWorkingDirectory, warning ?? CredentialWarning.Default);

    internal static IReadOnlyList<NuGetFeed> DiscoverFeeds(string workingDirectory, IReadOnlyList<string> userConfigs, string? machineConfig, string? shellWorkingDirectory, CredentialWarning warning) =>
        EffectiveFeeds(NuGetConfigPaths.Discover(workingDirectory, [.. userConfigs, machineConfig], shellWorkingDirectory), useDefault: true, warning);

    static IReadOnlyList<NuGetFeed> EffectiveFeeds(NuGetConfigPaths.Discovery discovery, bool useDefault, CredentialWarning? warning = null)
    {
        var layers = discovery.Files.Reverse().Select(file => new Layer(file, NuGetConfigFile.Read(file.Path))).ToArray();
        var state = new NuGetConfigState();
        for (var priority = 0; priority < layers.Length; priority++)
        {
            var (file, configuration) = layers[priority];
            if (configuration is not null)
            {
                state.ApplyFeeds(file, configuration, priority);
            }
        }

        var bindCredentials = TryApplyCredentials(state, layers, discovery.Block, warning ?? CredentialWarning.Default);

        if (useDefault && state.UseDefaultSource)
        {
            return [new NuGetFeed("nuget.org", "https://api.nuget.org/v3/index.json")];
        }

        return [.. state.EnabledSources
            .DistinctBy(source => SourceKey(source.Feed), StringComparer.OrdinalIgnoreCase)
            .Select(source => bindCredentials ? ForSource(source, state.Credentials.GetValueOrDefault(source.Feed.Name)) : source.Feed)];
    }

    static bool TryApplyCredentials(NuGetConfigState state, Layer[] layers, NuGetConfigPaths.CredentialBlock block, CredentialWarning warning)
    {
        var trustedLayers = layers.Where(layer => layer.File.Level == NuGetConfigPaths.ConfigLevel.UserOrMachine).ToArray();
        if (block == NuGetConfigPaths.CredentialBlock.None)
        {
            foreach (var (file, configuration) in trustedLayers)
            {
                if (configuration?.ReadVerifiedCredentials() is not { } credentials)
                {
                    block = NuGetConfigPaths.CredentialBlock.Unverifiable;
                    break;
                }
                state.ApplyCredentials(credentials, file);
            }
        }

        // Repository files are untrusted: only the presence of the section is read, never its content.
        // An unreadable file may have held credentials, so it warns generically.
        if (block != NuGetConfigPaths.CredentialBlock.None && layers.Any(layer => layer.Configuration?.HasCredentialSection != false))
        {
            warning.Emit(block);
        }
        return block == NuGetConfigPaths.CredentialBlock.None;
    }

    static string SourceKey(NuGetFeed feed) =>
        !NuGetClient.IsLocalFolder(feed) && Uri.TryCreate(feed.Url, UriKind.Absolute, out var source) ? source.GetLeftPart(UriPartial.Query) : feed.Url;

    static NuGetFeed ForSource(NuGetConfigState.Source source, NuGetConfigState.Credential? credential) =>
        credential?.File == source.File ? BindCredentials(source.Feed, credential.Values) : source.Feed;

    static NuGetFeed BindCredentials(NuGetFeed feed, NuGetConfigFile.CredentialValues credential)
    {
        var (username, clearText, encoded) = credential;
        if (!IsHttpsSource(feed.Url))
        {
            // Keep the HTTPS refusal at request time, without resolving any environment variables.
            return feed with { Username = username, Password = clearText ?? encoded };
        }

        return feed with
        {
            Username = ExpandEnvironment(username),
            Password = clearText is not null ? ExpandEnvironment(clearText) : DecodePassword(encoded)
        };
    }

    static bool IsHttpsSource(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var source) && source.Scheme == Uri.UriSchemeHttps && source.UserInfo.Length == 0;

    static string? DecodePassword(string? value)
    {
        var encoded = ExpandEnvironment(value);
        if (encoded is null)
        {
            return null;
        }

        try
        {
            return ExpandEnvironment(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(encoded)));
        }
        catch (FormatException)
        {
            return ExpandEnvironment(encoded);
        }
    }

    static string? ExpandEnvironment(string? value) =>
        value is null ? null : PlaceholderRegex.Replace(value, match =>
            Environment.GetEnvironmentVariable(match.Groups["name"].Value) ?? match.Value);

    sealed record Layer(NuGetConfigPaths.Candidate File, NuGetConfigFile? Configuration);
}
