// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.IO.Compression;

namespace Cratis.Cli.Commands.Ai.Usage;

internal sealed record AiSessionScan(
    IReadOnlyList<AiSessionRecord> Sessions,
    int FilesRead,
    int UnrecognizedFiles,
    int UnreadableFiles,
    int DuplicateFiles,
    int MalformedLines);

internal static class AiSessionLogs
{
    internal static AiSessionScan Scan(string root, DateTimeOffset? since, IReadOnlyList<IAiSessionLogReader> readers, AiUsageRedaction redaction, int repeatThreshold)
    {
        var sessions = new Dictionary<string, AiSessionRecord>(StringComparer.Ordinal);
        var filesRead = 0;
        var unrecognizedFiles = 0;
        var unreadableFiles = 0;
        var duplicateFiles = 0;
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        var paths = Directory.EnumerateFiles(root, "*.jsonl*", options)
            .Where(path => path.EndsWith(".jsonl", StringComparison.Ordinal) || path.EndsWith(".jsonl.gz", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);
        foreach (var path in paths)
        {
            AiSessionRecord? record;
            try
            {
                record = Read(path, readers, redaction, repeatThreshold);
            }
            catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
            {
                // Reader failures are local to this file. Do not report exception text from log processing.
                unreadableFiles++;
                continue;
            }

            if (record is null)
            {
                unrecognizedFiles++;
                continue;
            }
            filesRead++;
            if (sessions.TryAdd(record.Id, record)) continue;

            duplicateFiles++;
            var existing = sessions[record.Id];
            if (record.Ended is { } ended && (existing.Ended is null || ended > existing.Ended))
            {
                sessions[record.Id] = record;
            }
        }

        AiSessionRecord[] selected = [.. sessions.Values.Where(record => !(record.Started < since))];
        return new(selected, filesRead, unrecognizedFiles, unreadableFiles, duplicateFiles, selected.Sum(record => record.MalformedLines));
    }

    static AiSessionRecord? Read(string path, IReadOnlyList<IAiSessionLogReader> readers, AiUsageRedaction redaction, int repeatThreshold)
    {
        using var file = File.OpenRead(path);
        using var gzip = path.EndsWith(".gz", StringComparison.Ordinal) ? new GZipStream(file, CompressionMode.Decompress, leaveOpen: true) : null;
        using var stream = new StreamReader((Stream?)gzip ?? file, leaveOpen: true);
        while (stream.ReadLine() is { } firstLine)
        {
            if (string.IsNullOrWhiteSpace(firstLine)) continue;

            var reader = readers.FirstOrDefault(candidate => candidate.Recognizes(firstLine));
            return reader?.Read(Path.GetFileName(path), firstLine, ReadLines(stream), redaction, repeatThreshold);
        }
        return null;
    }

    static IEnumerable<string> ReadLines(StreamReader stream)
    {
        while (stream.ReadLine() is { } line) yield return line;
    }
}
