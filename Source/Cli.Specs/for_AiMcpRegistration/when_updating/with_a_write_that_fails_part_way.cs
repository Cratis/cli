// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiMcpRegistration.when_updating;

public class with_a_write_that_fails_part_way : given.a_screenplay_corpus
{
    const string Original = """{"mcpServers":{"other":{"command":"user-tool"}}}""";
    Exception _error;

    void Establish() => Write(".mcp.json", Original);

    void Because() => _error = Catch.Exception(() => AiCorpusSynchronizer.Synchronize(_project, _corpus, _configuration, new(false, AiFileOperations.Performing with
    {
        WriteConfigurationContent = (stream, _) =>
        {
            stream.WriteByte(0);
            stream.Flush();
            throw new InvalidOperationException("Injected failure.");
        }
    })));

    [Fact] void should_report_an_incomplete_configuration() => _error.ShouldBeOfExactType<AiConfigurationIncomplete>();
    [Fact] void should_name_the_kept_backup() => _error.Message.Contains(Backup(), StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_keep_the_original_bytes_in_the_backup() => File.ReadAllText(Backup()).ShouldEqual(Original);

    string Backup() => Directory.GetFiles(AiProjectPaths.PhysicalRoot(_project), ".mcp.json.*.bak").Single();
}
