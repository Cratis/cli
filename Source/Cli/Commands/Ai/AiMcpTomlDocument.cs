// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Tomlyn;
using Tomlyn.Model;
using Tomlyn.Parsing;
using Tomlyn.Syntax;

namespace Cratis.Cli.Commands.Ai;

/// <summary>
/// Adds a native Codex table and removes only its parsed tokens, never rewriting other TOML.
/// </summary>
internal sealed class AiMcpTomlDocument : IAiMcpDocument
{
    readonly AiMcpFile _file;
    readonly string _newLine;
    string _content;
    bool _changed;

    internal AiMcpTomlDocument(string project, string relative)
    {
        _file = new(project, relative);
        _content = _file.Original ?? string.Empty;
        var newline = _content.IndexOf('\n');
        _newLine = newline > 0 && _content[newline - 1] == '\r' ? "\r\n" : "\n";
        Parse();
    }

    public JsonNode? Get(string collection, string id)
    {
        var model = TomlSerializer.Deserialize<TomlTable>(WithoutBom(_content))!;
        if (!model.TryGetValue(collection, out var members)) return null;
        if (members is not TomlTable servers) throw new AiMcpConfigurationInvalid($"Codex '{collection}' must be a table.");
        return servers.TryGetValue(id, out var value) ? JsonSerializer.SerializeToNode(value) : null;
    }

    public bool Contains(string collection, string id) => Get(collection, id) is not null;

    public void Set(string collection, string id, JsonNode? value)
    {
        if (Contains(collection, id))
        {
            RemoveTable([collection, id], required: true);
            RemoveTable([collection, id, "env"], required: false);
            RemoveTable([collection, id, "http_headers"], required: false);
        }
        if (value is not null)
        {
            var separator = WithoutBom(_content).Length == 0 ? string.Empty : _newLine;
            _content += separator + Serialize(collection, id, value, _newLine);
        }

        // Inline parent tables and ambiguous dotted-key shapes must not be extended with invalid TOML.
        Parse();
        _changed = true;
    }

    public void Apply(AiFileOperations operations)
    {
        if (_changed) _file.Apply(_content, operations);
    }

    /// <summary>Renders the TOML tables for a Codex MCP member.</summary>
    /// <param name="collection">The collection name.</param>
    /// <param name="id">The member name.</param>
    /// <param name="value">The member value.</param>
    /// <param name="newLine">The line ending to write.</param>
    /// <returns>The serialized member, including its trailing line ending.</returns>
    internal static string Serialize(string collection, string id, JsonNode value, string newLine)
    {
        var table = $"{collection}.{id}";
        if (value["url"] is JsonValue url && url.TryGetValue<string>(out var resource))
        {
            var remote = new Dictionary<string, object>(StringComparer.Ordinal) { ["url"] = resource };
            return SerializeTable(table, remote, newLine) + SerializeSubtable(table, "http_headers", value, newLine);
        }

        TomlArray arguments = [.. value["args"]!.AsArray().Select(item => item!.GetValue<string>())];
        var stdio = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["command"] = value["command"]!.GetValue<string>(),
            ["args"] = arguments
        };
        return SerializeTable(table, stdio, newLine) + SerializeSubtable(table, "env", value, newLine);
    }

    static string SerializeSubtable(string table, string name, JsonNode value, string newLine)
    {
        if (value[name] is not JsonObject { Count: > 0 } members) return string.Empty;
        var entries = members.ToDictionary(member => member.Key, member => (object)member.Value!.GetValue<string>(), StringComparer.Ordinal);
        return SerializeTable($"{table}.{name}", entries, newLine);
    }

    static string SerializeTable(string table, Dictionary<string, object> entries, string newLine) =>
        $"[{table}]{newLine}{TomlSerializer.Serialize(entries).ReplaceLineEndings(newLine)}";

    static IEnumerable<string> Parts(KeySyntax key) => new[] { Value(key.Key!) }.Concat(key.DotKeys.Select(item => Value(item.Key!)));
    static string Value(BareKeyOrStringValueSyntax key) => key is StringValueSyntax quoted ? quoted.Value! : ((BareKeySyntax)key).Key!.Text!;
    static string WithoutBom(string content) => content.StartsWith('\uFEFF') ? content[1..] : content;

    void RemoveTable(string[] name, bool required)
    {
        var document = Parse();
        var table = document.Tables.SingleOrDefault(table => Parts(table.Name!).SequenceEqual(name, StringComparer.Ordinal));
        if (table is null && !required) return;
        if (table is null) throw new AiMcpConfigurationInvalid("Owned Codex MCP entry uses an inline or dotted-key shape that cannot be removed losslessly. Restore the installed table before updating.");
        var offset = _content.StartsWith('\uFEFF') ? 1 : 0;
        var headerStart = table.OpenBracket!.Span.Start.Offset;
        var spans = table.Items.Select(item => (Start: item.Key!.Span.Start.Offset, End: item.Value!.Span.End.Offset + 1))
            .Append((Start: headerStart, End: table.CloseBracket!.Span.End.Offset + 1));
        foreach (var span in spans.OrderByDescending(span => span.Start)) RemoveTokens(span.Start + offset, span.End + offset, offset, span.Start == headerStart);
    }

    void RemoveTokens(int start, int end, int offset, bool header)
    {
        // Remove the whole owned line only when its remaining trivia is whitespace. Comments and
        // unrelated lines retain their original bytes; indentation must not become a blank line.
        var lineStart = start;
        while (lineStart > 0 && _content[lineStart - 1] is ' ' or '\t') lineStart--;
        var lineEnd = end;
        while (lineEnd < _content.Length && _content[lineEnd] is ' ' or '\t' or '\r') lineEnd++;
        if ((lineStart == offset || _content[lineStart - 1] == '\n') && (lineEnd == _content.Length || _content[lineEnd] == '\n'))
        {
            start = lineStart;
            end = lineEnd < _content.Length ? lineEnd + 1 : lineEnd;
            if (header && end == _content.Length) start = SeparatorStart(start, offset);
        }
        _content = _content.Remove(start, end - start);
    }

    int SeparatorStart(int start, int offset)
    {
        // Set adds exactly one owned newline after nonempty content, even when the user's last
        // line is unterminated or already blank. Remove only that newline with an EOF table.
        var separator = start;
        if (separator > offset && _content[separator - 1] == '\n')
        {
            separator--;
            if (separator > offset && _content[separator - 1] == '\r') separator--;
        }
        return separator;
    }

    DocumentSyntax Parse()
    {
        var document = SyntaxParser.Parse(WithoutBom(_content));
        if (document.HasErrors) throw new AiMcpConfigurationInvalid($"Invalid or unsupported Codex TOML: {document.Diagnostics}");
        return document;
    }
}
