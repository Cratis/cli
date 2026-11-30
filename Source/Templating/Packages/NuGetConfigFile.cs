// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Xml;

namespace Cratis.Templating.Packages;

/// <summary>
/// Reads feed settings and separately checks whether the same document is safe to use for credentials.
/// </summary>
/// <param name="document">The parsed configuration document.</param>
sealed class NuGetConfigFile(XmlDocument document)
{
    const string Sources = "packageSources";
    const string Disabled = "disabledPackageSources";
    const string Credentials = "packageSourceCredentials";
    static readonly string[] _modeledSections = [Sources, Disabled, Credentials];
    static readonly string[] _credentialKeys = ["Username", "Password", "ClearTextPassword", "ValidAuthenticationTypes"];

    internal bool HasCredentialSection => CredentialSections.Any();

    IEnumerable<XmlElement> CredentialSections => document.GetElementsByTagName("*").OfType<XmlElement>()
        .Where(element => string.Equals(element.LocalName, Credentials, StringComparison.OrdinalIgnoreCase));

    internal static NuGetConfigFile? Read(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            var document = new XmlDocument { XmlResolver = null };
            document.Load(reader);
            return new(document);
        }
        catch (Exception error) when (error is XmlException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    internal Section<string> ReadSources() => ReadFeedSection(Sources, needsValue: true);

    internal Section<string> ReadDisabled() => ReadFeedSection(Disabled, needsValue: false);

    internal Section<CredentialValues>? ReadVerifiedCredentials()
    {
        try
        {
            var root = document.DocumentElement ?? throw Noncanonical();
            var sections = GetCanonicalSections(root);
            ValidateFeedSection(root, sections.GetValueOrDefault(Sources), Sources, ReadSource);
            ValidateFeedSection(root, sections.GetValueOrDefault(Disabled), Disabled, ReadDisabledEntry);
            var credentialSection = sections.GetValueOrDefault(Credentials);
            if (CredentialSections.Any(section => section != credentialSection && section.ParentNode != credentialSection))
            {
                throw Noncanonical();
            }

            return ReadSection(credentialSection, Credentials, ReadCredential);
        }
        catch (XmlException)
        {
            return null;
        }
    }

    static KeyValuePair<string, string>? ReadFeedEntry(XmlElement element, bool needsValue)
    {
        var key = element.GetAttributeNode("key")?.Value;
        var value = element.GetAttributeNode("value")?.Value;
        return key is not null && (!needsValue || value is not null) ? new(key, value ?? string.Empty) : null;
    }

    static Dictionary<string, XmlElement> GetCanonicalSections(XmlElement root)
    {
        if (CanonicalName(root) != "configuration" || root.HasAttributes)
        {
            throw Noncanonical();
        }

        Dictionary<string, XmlElement> sections = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (var element in root.ChildNodes.OfType<XmlElement>())
        {
            if (_modeledSections.Contains(element.LocalName, StringComparer.OrdinalIgnoreCase) &&
                !sections.TryAdd(CanonicalName(element), element))
            {
                throw Noncanonical();
            }
        }
        return sections;
    }

    static Section<T> ReadSection<T>(XmlElement? section, string name, Func<string, XmlElement, KeyValuePair<string, T>> readEntry)
    {
        if (section is null)
        {
            return new(false, []);
        }
        if (CanonicalName(section) != name || section.HasAttributes)
        {
            throw Noncanonical();
        }

        return ReadSettings(Children(section), readEntry);
    }

    static Section<T> ReadSettings<T>(IEnumerable<(string Name, XmlElement Element)> children, Func<string, XmlElement, KeyValuePair<string, T>> readEntry)
    {
        HashSet<string> keys = [with(StringComparer.OrdinalIgnoreCase)];
        List<KeyValuePair<string, T>> entries = [];
        var clearsInherited = false;
        foreach (var (tag, element) in children)
        {
            if (tag == "clear")
            {
                ValidateClear(element, clearsInherited);
                clearsInherited = true;
                entries.Clear();
                continue;
            }

            var entry = readEntry(tag, element);
            if (!keys.Add(entry.Key))
            {
                throw Noncanonical();
            }
            entries.Add(entry);
        }
        return new(clearsInherited, entries);
    }

    static void ValidateClear(XmlElement element, bool alreadyCleared)
    {
        if (alreadyCleared || element.HasAttributes || Children(element).Any())
        {
            throw Noncanonical();
        }
    }

    static KeyValuePair<string, string> ReadSource(string tag, XmlElement element)
    {
        var entry = ReadAdd(tag, element, needsValue: true, allowSourceMetadata: true);
        return !string.IsNullOrWhiteSpace(entry.Value) ? entry : throw Noncanonical();
    }

    static KeyValuePair<string, string> ReadDisabledEntry(string tag, XmlElement element) => ReadAdd(tag, element, needsValue: false);

    static KeyValuePair<string, CredentialValues> ReadCredential(string tag, XmlElement element)
    {
        if (element.HasAttributes)
        {
            throw Noncanonical();
        }

        return new(DecodeCredentialKey(tag), ReadCredentialValues(element));
    }

    static string DecodeCredentialKey(string tag)
    {
        var name = XmlConvert.DecodeName(tag);
        return !string.IsNullOrWhiteSpace(name) && !string.Equals(name, "clear", StringComparison.OrdinalIgnoreCase)
            ? name
            : throw Noncanonical();
    }

    static CredentialValues ReadCredentialValues(XmlElement element)
    {
        Dictionary<string, string> values = [];
        foreach (var (tag, child) in Children(element))
        {
            var (key, value) = ReadAdd(tag, child, needsValue: true);
            if (!_credentialKeys.Contains(key, StringComparer.Ordinal) || !values.TryAdd(key, value))
            {
                throw Noncanonical();
            }
        }

        var encoded = values.GetValueOrDefault("Password");
        var clearText = values.GetValueOrDefault("ClearTextPassword");
        if (values.Count == 0 || (encoded is not null && clearText is not null))
        {
            throw Noncanonical();
        }
        return new(values.GetValueOrDefault("Username"), clearText, encoded);
    }

    static KeyValuePair<string, string> ReadAdd(string tag, XmlElement element, bool needsValue, bool allowSourceMetadata = false)
    {
        if (tag != "add" || Children(element).Any())
        {
            throw Noncanonical();
        }

        var (key, value) = ReadAddAttributes(element, allowSourceMetadata);
        return !needsValue || value is not null ? new(key, value ?? string.Empty) : throw Noncanonical();
    }

    static (string Key, string? Value) ReadAddAttributes(XmlElement element, bool allowSourceMetadata)
    {
        string? key = null;
        string? value = null;
        foreach (XmlAttribute attribute in element.Attributes)
        {
            if (allowSourceMetadata && IsSourceMetadata(attribute))
            {
                continue;
            }

            switch (CanonicalName(attribute))
            {
                case "key":
                    key = attribute.Value;
                    break;
                case "value":
                    value = attribute.Value;
                    break;
                default:
                    throw Noncanonical();
            }
        }
        return !string.IsNullOrWhiteSpace(key) ? (key, value) : throw Noncanonical();
    }

    static bool IsSourceMetadata(XmlAttribute attribute) =>
        attribute.Prefix == "xmlns" ||
        (!string.Equals(attribute.LocalName, "key", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(attribute.LocalName, "value", StringComparison.OrdinalIgnoreCase));

    static IEnumerable<(string Name, XmlElement Element)> Children(XmlElement container)
    {
        foreach (XmlNode node in container.ChildNodes)
        {
            if (node is XmlElement element)
            {
                yield return (CanonicalName(element), element);
            }
            else if (node.NodeType is not (XmlNodeType.Comment or XmlNodeType.Whitespace))
            {
                throw Noncanonical();
            }
        }
    }

    static string CanonicalName(XmlNode node) =>
        node.NamespaceURI.Length == 0 && node.Prefix.Length == 0 ? node.LocalName : throw Noncanonical();

    static XmlException Noncanonical() => new("Unsupported NuGet configuration shape.");

    Section<string> ReadFeedSection(string name, bool needsValue)
    {
        List<KeyValuePair<string, string>> entries = [];
        var clearsInherited = false;
        foreach (var child in FeedSections(name).SelectMany(section => section.ChildNodes.OfType<XmlElement>()).Where(child => child.NamespaceURI.Length == 0))
        {
            if (child.Name == "clear")
            {
                clearsInherited = true;
                entries.Clear();
            }
            else if (child.Name == "add" && ReadFeedEntry(child, needsValue) is { } entry)
            {
                entries.Add(entry);
            }
        }
        return new(clearsInherited, entries);
    }

    IEnumerable<XmlElement> FeedSections(string name) => document.GetElementsByTagName(name, string.Empty).OfType<XmlElement>();

    void ValidateFeedSection(XmlElement root, XmlElement? section, string name, Func<string, XmlElement, KeyValuePair<string, string>> readEntry)
    {
        // Lenient discovery can also see nested sections. They must not change the sources used with credentials.
        if (FeedSections(name).Any(element => element.ParentNode != root))
        {
            throw Noncanonical();
        }

        _ = ReadSection(section, name, readEntry);
    }

    internal sealed record Section<T>(bool ClearsInherited, IReadOnlyList<KeyValuePair<string, T>> Entries);

    internal sealed record CredentialValues(string? Username, string? ClearTextPassword, string? EncodedPassword);
}
