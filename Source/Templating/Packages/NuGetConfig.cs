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
    /// then the user config, then machine config; nuget.org when nothing is configured.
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
    public static IReadOnlyList<NuGetFeed> ParseFeeds(string path)
    {
        var configuration = ReadConfiguration(path);
        return [.. configuration.Feeds.Where(feed => !configuration.Disabled.Contains(feed.Name))];
    }

    internal static IReadOnlyList<NuGetFeed> DiscoverFeeds(string workingDirectory, string userConfig, string? machineConfig = null) =>
        [.. EffectiveFeeds(NuGetConfigPaths.Discover(workingDirectory, userConfig, machineConfig))
            .DefaultIfEmpty(new NuGetFeed("nuget.org", "https://api.nuget.org/v3/index.json"))];

    static IEnumerable<NuGetFeed> EffectiveFeeds(IEnumerable<NuGetConfigPaths.Candidate> files)
    {
        HashSet<string> names = [with(StringComparer.OrdinalIgnoreCase)];
        HashSet<string> urls = [with(StringComparer.OrdinalIgnoreCase)];
        var credentials = new Dictionary<string, Credential>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            var configuration = ReadConfiguration(file.Path);
            foreach (var (name, node) in configuration.Credentials)
            {
                credentials.TryAdd(name, new(file, node));
            }

            foreach (var feed in configuration.Feeds.Where(feed => IsFirstSource(feed) && !configuration.Disabled.Contains(feed.Name)))
            {
                yield return ForSource(feed, file, credentials.GetValueOrDefault(feed.Name));
            }
        }

        bool IsFirstSource(NuGetFeed feed)
        {
            // Reserve both identifiers so a higher-priority override cannot leave an authenticated fallback.
            var newName = names.Add(feed.Name);
            var newUrl = urls.Add(SourceKey(feed));
            return newName && newUrl;
        }
    }

    static Configuration ReadConfiguration(string path)
    {
        var document = new XmlDocument();
        try
        {
            document.Load(path);
        }
        catch (XmlException)
        {
            return new([], [], []);
        }

        var disabled = SelectNodes(document, "//disabledPackageSources/add")
            .Where(node => string.Equals(node.Attributes?["value"]?.Value, "true", StringComparison.Ordinal))
            .Select(node => node.Attributes?["key"]?.Value)
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new(ReadSources(document), ReadCredentials(document), disabled);
    }

    static Dictionary<string, XmlNode> ReadCredentials(XmlDocument document)
    {
        var credentials = new Dictionary<string, XmlNode>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in SelectNodes(document, "//packageSourceCredentials/*"))
        {
            credentials[node.Name] = node;
        }
        return credentials;
    }

    static IEnumerable<NuGetFeed> ReadSources(XmlDocument document)
    {
        foreach (var node in SelectNodes(document, "//packageSources/add"))
        {
            var name = node.Attributes?["key"]?.Value;
            var url = node.Attributes?["value"]?.Value;
            if (name is not null && url is not null)
            {
                yield return new NuGetFeed(name, url);
            }
        }
    }

    static string SourceKey(NuGetFeed feed) =>
        !NuGetClient.IsLocalFolder(feed) && Uri.TryCreate(feed.Url, UriKind.Absolute, out var source) ? source.AbsoluteUri : feed.Url;

    static NuGetFeed ForSource(NuGetFeed feed, NuGetConfigPaths.Candidate file, Credential? credential) =>
        file.Trusted && credential?.File == file ? BindCredentials(feed, credential.Node) : feed;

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

    static XmlNode[] SelectNodes(XmlDocument document, string xpath) =>
        document.SelectNodes(xpath) is { } nodes ? [.. nodes.Cast<XmlNode>()] : [];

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

    sealed record Credential(NuGetConfigPaths.Candidate File, XmlNode Node);

    sealed record Configuration(IEnumerable<NuGetFeed> Feeds, Dictionary<string, XmlNode> Credentials, HashSet<string> Disabled);
}
