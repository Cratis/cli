// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.for_DirectMcpRegistration.when_installing;

public class remote_with_an_organization : given.a_home_and_a_project
{
    void Establish() => _platform = "macos";

    [Theory]
    [InlineData("claude", ".claude.json", "mcpServers", "http")]
    [InlineData("copilot", "Library/Application Support/Code/User/mcp.json", "servers", "http")]
    [InlineData("cursor", ".cursor/mcp.json", "mcpServers", null)]
    void should_register_the_organization_in_the_clients_http_entry(string client, string path, string collection, string? type)
    {
        InstallRemote(DirectMcpScope.User, [client], "acme");
        var expected = new JsonObject { ["url"] = $"{Origin}/mcp", ["headers"] = new JsonObject { ["X-Organization"] = "acme" } };
        if (type is not null) expected["type"] = type;
        JsonNode.DeepEquals(ReadJson(HomeFile(path))[collection]["cratis-direct"], expected).ShouldBeTrue();
    }
}
