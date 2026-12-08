// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.for_DirectMcpRegistration.when_installing;

public class remote_over_a_bridge_registration : given.a_home_and_a_project
{
    const string CodexFile = ".codex/config.toml";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_replace_an_owned_entry_when_switching_modes(bool remote)
    {
        if (remote) Install(DirectMcpScope.Project, ["codex"]);
        else InstallRemote(DirectMcpScope.Project, ["codex"], "acme");

        var result = remote ? InstallRemote(DirectMcpScope.Project, ["codex"]) : Install(DirectMcpScope.Project, ["codex"]);

        result.Changes.Single().Action.ShouldEqual("update");
        var entry = new AiMcpTomlDocument(_project, CodexFile).Get("mcp_servers", "cratis-direct").AsObject();
        if (remote)
        {
            entry["url"].GetValue<string>().ShouldEqual($"{Origin}/mcp");
            entry.ContainsKey("command").ShouldBeFalse();
        }
        else
        {
            entry["command"].GetValue<string>().ShouldEqual("cratis");
            entry.ContainsKey("url").ShouldBeFalse();
            entry.ContainsKey("http_headers").ShouldBeFalse();
        }
    }
}
