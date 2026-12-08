// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.for_DirectMcpRegistration.when_installing;

public class remote_for_claude_in_the_user_scope : given.a_home_and_a_project
{
    JsonObject _original;
    JsonObject _actual;

    void Establish()
    {
        _original = JsonNode.Parse("""{"theme":"dark","mcpServers":{"other":{"command":"keep"}}}""").AsObject();
        Write(HomeFile(".claude.json"), _original.ToJsonString());
    }

    void Because()
    {
        InstallRemote(DirectMcpScope.User, ["claude"]);
        _actual = ReadJson(HomeFile(".claude.json"));
    }

    [Fact] void should_register_only_the_http_endpoint() => JsonNode.DeepEquals(_actual["mcpServers"]["cratis-direct"], new JsonObject { ["type"] = "http", ["url"] = $"{Origin}/mcp" }).ShouldBeTrue();
    [Fact] void should_record_ownership() => DirectMcpManifest.Read(_home).Servers.Single().Id.ShouldEqual("cratis-direct");

    [Fact]
    void should_keep_other_servers_and_settings()
    {
        _original["theme"].GetValue<string>().ShouldEqual(_actual["theme"].GetValue<string>());
        JsonNode.DeepEquals(_actual["mcpServers"]["other"], _original["mcpServers"]["other"]).ShouldBeTrue();
    }
}
