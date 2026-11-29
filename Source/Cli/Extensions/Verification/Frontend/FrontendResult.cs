// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.Extensions.Verification.Frontend;

internal static class FrontendResult
{
    const string Frame = "CRATIS_EXTENSION_VERIFY ";

    internal static IReadOnlyList<string>? Read(string output)
    {
        var result = FindFrame(output);
        if (result is null || result.Length > 64 * 1024) return null;
        try
        {
            using var json = JsonDocument.Parse(result, new JsonDocumentOptions { MaxDepth = 4 });
            return ReadMessages(json.RootElement);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    static string? FindFrame(string output)
    {
        using var reader = new StringReader(output);
        string? result = null;
        while (reader.ReadLine() is { } line)
        {
            if (!line.StartsWith(Frame, StringComparison.Ordinal)) continue;
            if (result is not null) return null;
            result = line[Frame.Length..];
        }

        return result;
    }

    static IReadOnlyList<string>? ReadMessages(JsonElement root)
    {
        if (!HasSupportedSchema(root) || !root.TryGetProperty("problems", out var problems)) return null;
        if (problems.ValueKind != JsonValueKind.Array || problems.GetArrayLength() > 256) return null;

        var messages = new List<string>();
        foreach (var item in problems.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || item.GetString() is not { Length: > 0 and <= 2048 } message) return null;
            messages.Add(message);
        }

        return messages;
    }

    static bool HasSupportedSchema(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 2) return false;
        if (!root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number) return false;
        return version.TryGetInt32(out var number) && number == 1;
    }
}
