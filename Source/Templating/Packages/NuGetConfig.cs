// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Xml;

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
/// Repository sources are anonymous. Only a trusted file that supplies both the effective HTTPS
/// source and its credentials can use <c language="csharp">%ENV%</c> expansion.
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
        OperatingSystem.IsWindows() ? null : "/etc/nuget/NuGet.Config");

    /// <summary>
    /// Parses anonymous feeds from a single configuration file without establishing trust.
    /// </summary>
    /// <param name="path">The configuration file path.</param>
    /// <returns>The configured feeds that are not disabled.</returns>
    public static IReadOnlyList<NuGetFeed> ParseFeeds(string path) =>
        EffectiveFeeds([new(path, Trusted: false)], useDefault: false);

    internal static IReadOnlyList<NuGetFeed> DiscoverFeeds(string workingDirectory, string userConfig, string? machineConfig = null) =>
        EffectiveFeeds(NuGetConfigPaths.Discover(workingDirectory, userConfig, machineConfig), useDefault: true);

    static IReadOnlyList<NuGetFeed> EffectiveFeeds(IEnumerable<NuGetConfigPaths.Candidate> files, bool useDefault)
    {
        var state = new NuGetConfigState();
        var priority = 0;
        foreach (var file in files.Reverse())
        {
            if (!state.TryApply(file, priority++))
            {
                return [];
            }
        }

        if (useDefault && state.UseDefaultSource)
        {
            return [new NuGetFeed("nuget.org", "https://api.nuget.org/v3/index.json")];
        }

        return [.. state.EnabledSources
            .DistinctBy(source => SourceKey(source.Feed), StringComparer.OrdinalIgnoreCase)
            .Select(source => ForSource(source, state.Credentials.GetValueOrDefault(source.Feed.Name)))];
    }

    static string SourceKey(NuGetFeed feed) =>
        !NuGetClient.IsLocalFolder(feed) && Uri.TryCreate(feed.Url, UriKind.Absolute, out var source) ? source.GetLeftPart(UriPartial.Query) : feed.Url;

    static NuGetFeed ForSource(NuGetConfigState.Source source, NuGetConfigState.Credential? credential) =>
        source.File.Trusted && credential?.File == source.File ? BindCredentials(source.Feed, credential.Node) : source.Feed;

    static NuGetFeed BindCredentials(NuGetFeed feed, XmlNode credential)
    {
        var username = ReadTextCredential(credential, "Username");
        var clearText = ReadTextCredential(credential, "ClearTextPassword");
        var encoded = ReadTextCredential(credential, "Password");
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

    static string? ReadTextCredential(XmlNode source, string name) =>
        source.SelectSingleNode($"add[@key='{name}']")?.Attributes?["value"]?.Value;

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
