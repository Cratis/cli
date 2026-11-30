// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Xml;

namespace Cratis.Templating.Packages;

/// <summary>
/// Validates the supported NuGet XML shape and projects it into settings that no longer depend on XML name resolution.
/// </summary>
/// <param name="Sources">The source settings from this file.</param>
/// <param name="Disabled">The disabled source settings from this file.</param>
/// <param name="Credentials">The unexpanded credentials from this file.</param>
sealed record NuGetConfigFile(
    NuGetConfigFile.Section<string> Sources,
    NuGetConfigFile.Section<string> Disabled,
    NuGetConfigFile.Section<NuGetConfigFile.CredentialValues> Credentials)
{
    static readonly string[] _sourceAttributes = ["protocolVersion", "allowInsecureConnections", "disableTLSCertificateValidation"];
    static readonly string[] _credentialKeys = ["Username", "Password", "ClearTextPassword", "ValidAuthenticationTypes"];

    internal static NuGetConfigFile? Read(string path, bool readCredentials)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            var document = new XmlDocument { XmlResolver = null };
            document.Load(reader);
            return ReadConfiguration(document.DocumentElement ?? throw Noncanonical(), readCredentials);
        }
        catch (Exception error) when (error is XmlException or IOException or UnauthorizedAccessException)
        {
            var safePath = string.Concat(path.Select(character => char.IsControl(character) ? '?' : character));
            Console.Error.WriteLine($"Warning: NuGet config '{safePath}' could not be read as canonical settings. Template feeds will not use credentials.");
            return null;
        }
    }

    static NuGetConfigFile ReadConfiguration(XmlElement root, bool readCredentials)
    {
        if (CanonicalName(root) != "configuration" || root.HasAttributes)
        {
            throw Noncanonical();
        }

        // Unrelated sections are not consumed; modeled sections must have one exact spelling and occurrence.
        Dictionary<string, XmlElement> sections = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (var (name, element) in Children(root))
        {
            if (!readCredentials && string.Equals(name, "packageSourceCredentials", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!sections.TryAdd(name, element))
            {
                throw Noncanonical();
            }
        }

        return new(
            ReadSection(sections.GetValueOrDefault("packageSources"), "packageSources", ReadSource),
            ReadSection(sections.GetValueOrDefault("disabledPackageSources"), "disabledPackageSources", ReadDisabled),
            ReadSection(sections.GetValueOrDefault("packageSourceCredentials"), "packageSourceCredentials", ReadCredentials));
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
        var entry = ReadAdd(tag, element, needsValue: true, _sourceAttributes);
        return !string.IsNullOrWhiteSpace(entry.Value) ? entry : throw Noncanonical();
    }

    static KeyValuePair<string, string> ReadDisabled(string tag, XmlElement element) => ReadAdd(tag, element, needsValue: false);

    static KeyValuePair<string, CredentialValues> ReadCredentials(string tag, XmlElement element)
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

    static KeyValuePair<string, string> ReadAdd(string tag, XmlElement element, bool needsValue, string[]? extraAttributes = null)
    {
        if (tag != "add" || Children(element).Any())
        {
            throw Noncanonical();
        }

        var (key, value) = ReadAddAttributes(element, extraAttributes);
        return !needsValue || value is not null ? new(key, value ?? string.Empty) : throw Noncanonical();
    }

    static (string Key, string? Value) ReadAddAttributes(XmlElement element, string[]? extraAttributes)
    {
        string? key = null;
        string? value = null;
        foreach (XmlAttribute attribute in element.Attributes)
        {
            switch (CanonicalName(attribute))
            {
                case "key":
                    key = attribute.Value;
                    break;
                case "value":
                    value = attribute.Value;
                    break;
                case var name when extraAttributes?.Contains(name, StringComparer.Ordinal) == true:
                    // Accept NuGet source metadata without changing the CLI's transport policy.
                    break;
                default:
                    throw Noncanonical();
            }
        }
        return !string.IsNullOrWhiteSpace(key) ? (key, value) : throw Noncanonical();
    }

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

    internal sealed record Section<T>(bool ClearsInherited, IReadOnlyList<KeyValuePair<string, T>> Entries);

    internal sealed record CredentialValues(string? Username, string? ClearTextPassword, string? EncodedPassword);
}
