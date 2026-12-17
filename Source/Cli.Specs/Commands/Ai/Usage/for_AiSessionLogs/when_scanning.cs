// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.IO.Compression;

namespace Cratis.Cli.Commands.Ai.Usage.for_AiSessionLogs;

[Collection(CliSpecsCollection.Name)]
public class when_scanning : Specification
{
    const string Plain = "0d03b07b-20fd-4cb9-a49b-3f13d06c06ce";
    const string Compressed = "14aab92a-8316-47fb-94cc-3690d718af0b";
    const string Duplicate = "37feb6b9-21e3-46a2-bf7c-3b1942134267";
    const string Old = "61539690-e5f2-406c-a704-546a159dc79b";
    string _root;
    AiSessionScan _scan;

    void Establish()
    {
        _root = Directory.CreateTempSubdirectory("cli-usage-spec-").FullName;
        Directory.CreateDirectory(Path.Combine(_root, "child"));
        File.WriteAllText(Path.Combine(_root, "plain.jsonl"), Header(Plain));
        Compress("child/compressed.jsonl.gz", $"\n{Header(Compressed)}");
        File.WriteAllText(Path.Combine(_root, "claude.jsonl"), """{"type":"user","message":{"content":"synthetic"}}""");
        File.WriteAllText(Path.Combine(_root, "corrupt.jsonl.gz"), "not gzip");
        File.WriteAllText(Path.Combine(_root, "duplicate.jsonl"), Header(Duplicate));
        const string laterEntry = """{"type":"message","timestamp":"2026-10-01T10:01:00Z","message":{"role":"user"}}""";
        Compress("duplicate.jsonl.gz", string.Join('\n', Header(Duplicate), laterEntry));
        File.WriteAllText(Path.Combine(_root, "old.jsonl"), Header(Old, "2026-09-30T10:00:00Z"));
    }

    void Because() => _scan = AiSessionLogs.Scan(_root, new(2026, 10, 1, 0, 0, 0, TimeSpan.Zero), [new PiSessionLogReader()], new("/home/spec-user", []), 5);

    void Destroy() => Directory.Delete(_root, recursive: true);

    [Fact] void should_read_compressed_sessions() => _scan.Sessions.Any(record => record.Id == Compressed).ShouldBeTrue();
    [Fact] void should_count_unrecognized_files() => _scan.UnrecognizedFiles.ShouldEqual(1);
    [Fact] void should_count_unreadable_files() => _scan.UnreadableFiles.ShouldEqual(1);
    [Fact] void should_count_each_session_once() => (_scan.DuplicateFiles, _scan.Sessions.Count).ShouldEqual((1, 3));
    [Fact] void should_keep_the_later_copy_of_a_session() => _scan.Sessions.Single(record => record.Id == Duplicate).UserMessages.ShouldEqual(1);
    [Fact] void should_skip_sessions_before_since() => _scan.Sessions.Any(record => record.Id == Old).ShouldBeFalse();

    static string Header(string id, string timestamp = "2026-10-01T10:00:00Z") =>
        $$$$$"""{"type":"session","version":3,"id":"{{{{{id}}}}}","timestamp":"{{{{{timestamp}}}}}","cwd":"/home/spec-user/example"}""";

    void Compress(string path, string content)
    {
        using var file = File.Create(Path.Combine(_root, path));
        using var gzip = new GZipStream(file, CompressionMode.Compress);
        using var writer = new StreamWriter(gzip);
        writer.Write(content);
    }
}
