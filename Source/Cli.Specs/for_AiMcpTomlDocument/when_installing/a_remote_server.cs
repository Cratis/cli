// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Cli.for_AiMcpTomlDocument.when_installing;

public class a_remote_server : given.a_document
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_write_the_current_endpoint_and_headers_without_changing_other_content(bool replacing)
    {
        var path = Path.Combine(_project, "config.toml");
        const string previous = "[mcp_servers.direct]\r\nurl = 'https://old.example/mcp'\r\n[mcp_servers.direct.http_headers]\r\nX-Organization = 'old'\r\n";
        File.WriteAllText(path, Original + (replacing ? previous : string.Empty) + Following);
        var document = new AiMcpTomlDocument(_project, "config.toml");
        var entry = JsonNode.Parse("""{"url":"https://direct.example/mcp","http_headers":{"X-Organization":"acme"}}""");

        document.Set("mcp_servers", "direct", entry);
        document.Apply(AiFileOperations.Performing);

        JsonNode.DeepEquals(new AiMcpTomlDocument(_project, "config.toml").Get("mcp_servers", "direct"), entry).ShouldBeTrue();
        Content().StartsWith(Original + Following, StringComparison.Ordinal).ShouldBeTrue();
    }
}
