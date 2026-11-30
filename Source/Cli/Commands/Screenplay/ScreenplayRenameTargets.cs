// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Screenplay;

internal static class ScreenplayRenameTargets
{
    internal static JsonElement[] Find(IEnumerable<JsonElement> entries, string address, string? kind)
    {
        var nodes = entries.ToDictionary(entry => Key(entry.GetProperty("handle")), StringComparer.Ordinal);
        return [.. nodes.Values.Where(entry =>
            (kind is null || string.Equals(Kind(entry), kind, StringComparison.OrdinalIgnoreCase)) &&
            Address(entry, nodes) == address)];
    }

    internal static string? Kind(JsonElement entry) => entry.GetProperty("address") is { ValueKind: JsonValueKind.Object } address
        ? address.GetProperty("kind").GetString()
        : entry.GetProperty("kind").GetString() == "ProvideSyntax" ? "Provide" : null;

    static string? Address(JsonElement entry, Dictionary<string, JsonElement> nodes)
    {
        if (entry.GetProperty("address") is { ValueKind: JsonValueKind.Object } address)
        {
            var parts = address.GetProperty("parts").EnumerateArray().ToArray();
            return parts.All(part => part.GetProperty("kind").GetString() is "Application" or "Module" or "Feature" or "Slice" or "Declaration")
                ? string.Join('.', parts.Skip(1).Select(part => part.GetProperty("key").GetString()))
                : null;
        }

        if (Kind(entry) != "Provide") return null;
        var names = new Stack<string?>();
        names.Push(entry.GetProperty("name").GetString());
        while (entry.GetProperty("parent") is { ValueKind: JsonValueKind.Object } parent)
        {
            entry = nodes[Key(parent)];
            if (entry.GetProperty("kind").GetString() is "ModuleSyntax" or "FeatureSyntax" or "SliceSyntax") names.Push(entry.GetProperty("name").GetString());
        }
        return string.Join('.', names);
    }

    static string Key(JsonElement handle) => handle.GetRawText();
}
