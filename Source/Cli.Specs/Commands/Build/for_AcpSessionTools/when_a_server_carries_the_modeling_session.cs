// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Cli.Commands.Build.for_AcpSessionTools;

public class when_a_server_carries_the_modeling_session : Specification
{
    const string SessionId = "1d2c3b4a-5e6f-4a7b-8c9d-0e1f2a3b4c5d";
    IReadOnlyList<BuildAgentTool> _tools;
    JsonArray _acp;
    JsonObject _claude;

    void Establish() => _tools = [.. given.a_session.With().Tools.Select(tool => tool.Name != BuildSessionTools.Studio
        ? tool
        : tool with { Arguments = [.. tool.Arguments, "--session", SessionId] })];

    void Because()
    {
        _acp = AcpSessionTools.For(_tools, supportsHttp: true);
        _claude = ClaudeCodeArguments.McpConfiguration(_tools);
    }

    [Fact] void should_bind_the_modeling_session_for_acp() => _acp.ToJsonString().ShouldContain(SessionId);
    [Fact] void should_not_send_a_studio_bearer_to_acp() => _acp.ToJsonString().ShouldNotContain("Authorization");
    [Fact] void should_bind_the_modeling_session_for_claude() => _claude.ToJsonString().ShouldContain(SessionId);

    [Fact] void should_not_write_the_studio_token_into_claude_codes_configuration() =>
        _claude.ToJsonString().ShouldNotContain(given.a_session.StudioToken);
}
