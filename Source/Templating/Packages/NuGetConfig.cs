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
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "NuGet", "NuGet.Config"),
        OperatingSystem.IsWindows() ? null : "/etc/nuget/NuGet.Config",
        OperatingSystem.IsWindows() ? null : Environment.GetEnvironmentVariable("PWD"));

    /// <summary>
    /// Parses anonymous feeds from a single configuration file without establishing trust.
    /// </summary>
    /// <param name="path">The configuration file path.</param>
    /// <returns>The configured feeds that are not disabled.</returns>
    public static IReadOnlyList<NuGetFeed> ParseFeeds(string path) =>
        EffectiveFeeds([new(path, Trusted: false)], useDefault: false, canAuthenticate: false);

    internal static IReadOnlyList<NuGetFeed> DiscoverFeeds(string workingDirectory, string userConfig, string? machineConfig = null, string? shellWorkingDirectory = null)
    {
        var (files, canAuthenticate) = NuGetConfigPaths.Discover(workingDirectory, userConfig, machineConfig, shellWorkingDirectory);
        if (!canAuthenticate)
        {
            Console.Error.WriteLine("Warning: Template feed credentials are disabled because a repository NuGet config was found or the config search path could not be verified. In CI, remove the repository NuGet config and define feeds and %TOKEN% credentials in the user-level NuGet config.");
        }

        return EffectiveFeeds(files, useDefault: true, canAuthenticate);
    }

    static IReadOnlyList<NuGetFeed> EffectiveFeeds(IEnumerable<NuGetConfigPaths.Candidate> files, bool useDefault, bool canAuthenticate)
    {
        var layers = files.Reverse().Select(file => (File: file, Configuration: NuGetConfigFile.Read(file.Path, file.ReadCredentials))).ToArray();
        var bindCredentials = canAuthenticate && layers.All(layer => layer.Configuration is not null);
        var state = new NuGetConfigState();
        for (var priority = 0; priority < layers.Length; priority++)
        {
            var (file, configuration) = layers[priority];
            state.Apply(file, configuration, priority);
        }

        if (useDefault && state.UseDefaultSource)
        {
            return [new NuGetFeed("nuget.org", "https://api.nuget.org/v3/index.json")];
        }

        return [.. state.EnabledSources
            .DistinctBy(source => SourceKey(source.Feed), StringComparer.OrdinalIgnoreCase)
            .Select(source => bindCredentials ? ForSource(source, state.Credentials.GetValueOrDefault(source.Feed.Name)) : source.Feed)];
    }

    static string SourceKey(NuGetFeed feed) =>
        !NuGetClient.IsLocalFolder(feed) && Uri.TryCreate(feed.Url, UriKind.Absolute, out var source) ? source.GetLeftPart(UriPartial.Query) : feed.Url;

    static NuGetFeed ForSource(NuGetConfigState.Source source, NuGetConfigState.Credential? credential) =>
        source.File.Trusted && credential?.File == source.File ? BindCredentials(source.Feed, credential.Values) : source.Feed;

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
}
