// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Xml;

namespace Cratis.Templating.Packages;

/// <summary>
/// Applies configuration files from lowest to highest precedence, keeping the file of each surviving definition.
/// </summary>
sealed class NuGetConfigState
{
    readonly Dictionary<string, Source> _sources = [with(StringComparer.OrdinalIgnoreCase)];
    readonly HashSet<string> _disabled = [with(StringComparer.OrdinalIgnoreCase)];
    bool _sourcesConfigured;

    internal Dictionary<string, Credential> Credentials { get; } = [with(StringComparer.OrdinalIgnoreCase)];

    internal bool UseDefaultSource => !_sourcesConfigured && !_disabled.Contains("nuget.org");

    internal IEnumerable<Source> EnabledSources => _sources.Values
        .Where(source => !_disabled.Contains(source.Feed.Name))
        .OrderByDescending(source => source.Priority)
        .ThenBy(source => source.Position);

    internal bool TryApply(NuGetConfigPaths.Candidate file, int priority)
    {
        if (ReadConfiguration(file.Path) is not { } configuration)
        {
            // An invalid configuration may have cleared or overridden any inherited entry.
            _sources.Clear();
            _disabled.Clear();
            Credentials.Clear();
            _sourcesConfigured = true;
            return true;
        }

        if (HasAmbiguousClears(configuration))
        {
            // NuGet can retain entries between repeated clears in one section.
            return false;
        }

        ApplySources(Elements(configuration, "packageSources/*"), file, priority);
        ApplyDisabled(Elements(configuration, "disabledPackageSources/*"));
        ApplyCredentials(Elements(configuration, "packageSourceCredentials/*"), file);
        return true;
    }

    static bool HasAmbiguousClears(XmlElement configuration) => configuration.SelectSingleNode(
        "(packageSources/clear)[2] | (disabledPackageSources/clear)[2] | (packageSourceCredentials/clear[not(node())])[2]") is not null;

    static XmlElement? ReadConfiguration(string path)
    {
        var document = new XmlDocument();
        try
        {
            document.Load(path);
            var root = document.DocumentElement;
            return root is not null && string.Equals(root.Name, "configuration", StringComparison.Ordinal) && root.NamespaceURI.Length == 0
                ? root
                : null;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    static IEnumerable<XmlElement> Elements(XmlElement root, string xpath) =>
        root.SelectNodes(xpath)?.OfType<XmlElement>() ?? [];

    static bool ReadEntry(XmlElement element, out string name, out string value)
    {
        name = element.GetAttribute("key");
        value = element.GetAttribute("value");
        return element.Name == "add" && name.Length > 0;
    }

    void ApplySources(IEnumerable<XmlElement> elements, NuGetConfigPaths.Candidate file, int priority)
    {
        var position = 0;
        foreach (var element in elements)
        {
            if (element.Name == "clear")
            {
                _sources.Clear();
                _sourcesConfigured = true;
            }
            else if (ReadEntry(element, out var name, out var url))
            {
                SetSource(new(name, url), file, priority, position++);
            }
        }
    }

    void SetSource(NuGetFeed feed, NuGetConfigPaths.Candidate file, int priority, int position)
    {
        _sourcesConfigured = true;
        if (string.IsNullOrWhiteSpace(feed.Url))
        {
            _sources.Remove(feed.Name);
            return;
        }
        _sources[feed.Name] = new(feed, file, priority, position);
    }

    void ApplyDisabled(IEnumerable<XmlElement> elements)
    {
        foreach (var element in elements)
        {
            if (element.Name == "clear")
            {
                _disabled.Clear();
            }
            else if (ReadEntry(element, out var name, out _))
            {
                _disabled.Add(name);
            }
        }
    }

    void ApplyCredentials(IEnumerable<XmlElement> elements, NuGetConfigPaths.Candidate file)
    {
        var hasCredentials = false;
        foreach (var element in elements)
        {
            if (element.Name == "clear" && !element.HasChildNodes)
            {
                Credentials.Clear();
            }
            else
            {
                Credentials[XmlConvert.DecodeName(element.LocalName)] = new(file, element);
                hasCredentials = true;
            }
        }

        if (file.InsideCheckout && hasCredentials)
        {
            Console.Error.WriteLine("Warning: NuGet user or machine config credentials were ignored because the config path crosses the source tree.");
        }
    }

    internal sealed record Source(NuGetFeed Feed, NuGetConfigPaths.Candidate File, int Priority, int Position);

    internal sealed record Credential(NuGetConfigPaths.Candidate File, XmlElement Node);
}
