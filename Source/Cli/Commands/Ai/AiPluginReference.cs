// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Cli.Commands.Ai;

/// <summary>A project-owned selection of skills from a third-party plugin.</summary>
/// <param name="Name">The unique plugin name.</param>
/// <param name="Source">A project-relative folder or an allowed Git repository URL.</param>
/// <param name="Ref">An optional Git branch, tag, or full commit hash.</param>
/// <param name="Path">An optional subfolder under the plugin checkout.</param>
/// <param name="Skills">Optional names of skills to install. Null selects all skills.</param>
public sealed partial record AiPluginReference(string Name, string Source, string? Ref = null, string? Path = null, IReadOnlyList<string>? Skills = null)
{
    internal bool IsLocal => Source.StartsWith("./", StringComparison.Ordinal);

    [GeneratedRegex(@"\A[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PluginName { get; }

    [GeneratedRegex(@"\A[A-Za-z0-9._/][A-Za-z0-9._/-]*\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex GitRef { get; }

    [GeneratedRegex(@"\A(?:[0-9a-fA-F]{40}|[0-9a-fA-F]{64})\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex CommitHash { get; }

    [GeneratedRegex(@"\A[A-Za-z0-9._-]+@[A-Za-z0-9][A-Za-z0-9.-]*:[^-]", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ScpSource { get; }

    [GeneratedRegex(@"\A[A-Za-z0-9._][A-Za-z0-9._-]*\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SshUser { get; }

    /// <summary>Gets whether a reference is a full commit hash (40 hexadecimal characters, or 64 for a SHA-256 repository).</summary>
    /// <param name="reference">The configured reference.</param>
    /// <returns>True when the reference is a full commit hash.</returns>
    internal static bool IsCommitHash(string reference) => CommitHash.IsMatch(reference);

    internal static IReadOnlyList<AiPluginReference>? Read(JsonElement document)
    {
        if (!document.TryGetProperty("plugins", out var plugins)) return null;
        if (document.EnumerateObject().Count(property => property.NameEquals("plugins")) > 1) throw new AiMcpConfigurationInvalid("Duplicate plugins section.");
        if (plugins.ValueKind != JsonValueKind.Array) throw new AiMcpConfigurationInvalid("plugins must be an array.");

        List<AiPluginReference> selection = [];
        foreach (var entry in plugins.EnumerateArray()) selection.Add(ReadEntry(entry));
        Validate(selection);
        return selection;
    }

    internal static void Validate(IReadOnlyList<AiPluginReference> plugins)
    {
        HashSet<string> names = [with(StringComparer.Ordinal)];
        foreach (var plugin in plugins)
        {
            if (!IsName(plugin.Name)) throw Invalid(plugin.Name, "name");
            if (!names.Add(plugin.Name)) throw Invalid(plugin.Name, "duplicate name");
            ValidateSource(plugin);
            if (plugin.Path is not null && !IsRelative(plugin.Path)) throw Invalid(plugin.Name, "path");
            if (plugin.Skills?.Any(skill => !IsName(skill)) == true) throw Invalid(plugin.Name, "skills");
        }
    }

    static void ValidateSource(AiPluginReference plugin)
    {
        if (string.IsNullOrEmpty(plugin.Source) || (plugin.IsLocal ? !IsRelative(plugin.Source[2..]) : !IsGitSource(plugin)))
        {
            throw Invalid(plugin.Name, "source");
        }
        if (plugin.Ref is not null && (plugin.IsLocal || !GitRef.IsMatch(plugin.Ref))) throw Invalid(plugin.Name, "ref");
    }

    static AiPluginReference ReadEntry(JsonElement entry)
    {
        const string Unnamed = "(unnamed)";
        if (entry.ValueKind != JsonValueKind.Object) throw Invalid(Unnamed, "entry (expected an object)");
        var name = entry.TryGetProperty("name", out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : Unnamed;
        string? source = null;
        string? reference = null;
        string? path = null;
        IReadOnlyList<string>? skills = null;
        HashSet<string> properties = [with(StringComparer.Ordinal)];
        foreach (var property in entry.EnumerateObject())
        {
            if (!properties.Add(property.Name)) throw Invalid(name, $"duplicate {property.Name}");
            switch (property.Name)
            {
                case "name" when property.Value.ValueKind == JsonValueKind.String:
                    break;
                case "source":
                    source = ReadString(name, property);
                    break;
                case "ref":
                    reference = ReadString(name, property);
                    break;
                case "path":
                    path = ReadString(name, property);
                    break;
                case "skills" when property.Value.ValueKind == JsonValueKind.Array:
                    skills = [.. property.Value.EnumerateArray().Select(skill => skill.ValueKind == JsonValueKind.String ? skill.GetString()! : throw Invalid(name, "skills"))];
                    break;
                default:
                    throw Invalid(name, property.Name);
            }
        }
        return new(name, source ?? throw Invalid(name, "source (required)"), reference, path, skills);
    }

    static string ReadString(string name, JsonProperty property) =>
        property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString()! : throw Invalid(name, property.Name);

    static bool IsName(string? name) => name is { Length: > 0 and <= 64 } && PluginName.IsMatch(name);

    static bool IsRelative(string path) =>
        !string.IsNullOrWhiteSpace(path) && !path.StartsWith('/') && !path.Contains('\\') && !path.Contains(':') &&
        !path.Any(char.IsControl) && !path.Split('/', StringSplitOptions.RemoveEmptyEntries).Any(IsUnsafeSegment);

    static bool IsUnsafeSegment(string segment) => segment == ".." ||
        (OperatingSystem.IsWindows() && segment != "." && (segment.EndsWith('.') || segment.EndsWith(' ')));

    static bool IsGitSource(AiPluginReference plugin)
    {
        var source = plugin.Source;
        if (HasUnsafeGitCharacters(source)) return false;
        var schemeEnd = source.IndexOf("://", StringComparison.Ordinal);
        if (schemeEnd < 0) return ScpSource.IsMatch(source);
        var scheme = source[..schemeEnd];
        if (scheme is not ("https" or "ssh" or "file")) return false;

        var authority = source[(schemeEnd + 3)..].Split('/', '?', '#')[0];
        return HasAllowedAuthority(plugin.Name, scheme, authority) &&
            Uri.TryCreate(source, UriKind.Absolute, out var uri) && !uri.Host.StartsWith('-') &&
            (scheme == "file" || uri.Host.Length != 0);
    }

    static bool HasUnsafeGitCharacters(string source) => source.StartsWith('-') || source.Contains('\\') ||
        source.Any(character => char.IsWhiteSpace(character) || char.IsControl(character));

    static bool HasAllowedAuthority(string name, string scheme, string authority)
    {
        var userEnd = authority.LastIndexOf('@');
        if (userEnd >= 0 && (scheme != "ssh" || !SshUser.IsMatch(authority[..userEnd])))
        {
            throw new AiMcpConfigurationInvalid($"Plugin '{name}' source URL must not contain credentials. Configure Git authentication separately.");
        }
        return !authority[(userEnd + 1)..].StartsWith('-');
    }

    static AiMcpConfigurationInvalid Invalid(string name, string setting) => new($"Plugin '{name}' has an invalid {setting} setting.");
}
