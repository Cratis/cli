// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

internal static class ScreenplayRenameTargets
{
    static readonly HashSet<string> _addressPartKinds = ["Application", "Module", "Feature", "Slice", "Declaration"];
    static readonly HashSet<string> _ownerKinds = ["ModuleSyntax", "FeatureSyntax", "SliceSyntax"];

    internal static JsonElement[] Find(IEnumerable<JsonElement> entries, string address, string? kind)
    {
        var nodes = entries.ToDictionary(entry => Key(entry.GetProperty("handle")), StringComparer.Ordinal);
        return [.. nodes.Values.Where(entry =>
            (kind is null || string.Equals(Kind(entry), kind, StringComparison.OrdinalIgnoreCase)) &&
            Address(entry, nodes) == address)];
    }

    internal static string? Kind(JsonElement entry)
    {
        if (entry.GetProperty("address") is { ValueKind: JsonValueKind.Object } address) return address.GetProperty("kind").GetString();
        return entry.GetProperty("kind").GetString() == "ProvideSyntax" ? "Provide" : null;
    }

    static string? Address(JsonElement entry, Dictionary<string, JsonElement> nodes)
    {
        if (entry.GetProperty("address") is { ValueKind: JsonValueKind.Object } address)
        {
            var parts = address.GetProperty("parts").EnumerateArray().ToArray();
            return parts.All(part => _addressPartKinds.Contains(part.GetProperty("kind").GetString() ?? string.Empty))
                ? string.Join('.', parts.Skip(1).Select(part => part.GetProperty("key").GetString()))
                : null;
        }

        if (Kind(entry) != "Provide") return null;
        var names = new Stack<string?>();
        names.Push(entry.GetProperty("name").GetString());
        while (entry.GetProperty("parent") is { ValueKind: JsonValueKind.Object } parent)
        {
            entry = nodes[Key(parent)];
            if (_ownerKinds.Contains(entry.GetProperty("kind").GetString() ?? string.Empty)) names.Push(entry.GetProperty("name").GetString());
        }
        return string.Join('.', names);
    }

    static string Key(JsonElement handle) => handle.GetRawText();
}
