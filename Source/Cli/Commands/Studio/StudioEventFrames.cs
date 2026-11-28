// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;

namespace Cratis.Cli.Commands.Studio;

/// <summary>Frames UTF-8 event data under one wire-byte budget, counting even ignored events and heartbeat comments.</summary>
internal sealed class StudioEventFrames
{
    const int MaxFrames = 256;
    readonly List<string> _data = [];
    bool _message = true;
    int _frames;

    internal static async IAsyncEnumerable<string> Read(Stream stream, int limit, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var frames = new StudioEventFrames();
        await foreach (var line in Lines(stream, limit, cancellationToken))
        {
            if (frames.Accept(line) is { } data) yield return data;
        }
    }

    static async IAsyncEnumerable<string> Lines(Stream stream, int remaining, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var buffer = new byte[8192];
        await using var line = new MemoryStream();
        var skipLf = false;
        int count;
        while ((count = await stream.ReadAsync(buffer, cancellationToken)) != 0)
        {
            for (var index = 0; index < count; index++)
            {
                if (--remaining < 0) throw Invalid();
                var next = buffer[index];
                var skip = skipLf && next == '\n';
                skipLf = next == '\r';
                if (skip) continue;
                if (next is (byte)'\n' or (byte)'\r')
                {
                    yield return Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length);
                    line.SetLength(0);
                }
                else
                {
                    line.WriteByte(next);
                }
            }
        }
    }

    static StudioMcpError Invalid() => new("Studio returned no matching successful MCP response.");

    string? Accept(string line)
    {
        if (line.Length == 0) return Finish();
        var colon = line.IndexOf(':');
        var field = colon < 0 ? line : line[..colon];
        var value = colon < 0 ? string.Empty : line[(colon + 1)..];
        if (value.StartsWith(' ')) value = value[1..];
        if (field == "event") _message = value.Length == 0 || value == "message";
        if (field == "data") _data.Add(value);
        return null;
    }

    string? Finish()
    {
        if (++_frames > MaxFrames) throw Invalid();
        var data = _message ? string.Join('\n', _data) : null;
        _data.Clear();
        _message = true;
        return string.IsNullOrWhiteSpace(data) ? null : data;
    }
}
