// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Cli.Commands.Direct;
using Tomlyn;
using Tomlyn.Model;

namespace Cratis.Cli.for_DirectMcpRegistration.when_installing;

public class remote_in_dry_run : given.a_home_and_a_project
{
    const string CodexFile = ".codex/config.toml";

    void Because() => _plan = InstallRemote(DirectMcpScope.Project, ["codex"], "acme", dryRun: true);

    [Fact]
    void should_preview_the_entry_that_is_then_written_and_owned()
    {
        File.Exists(ProjectFile(CodexFile)).ShouldBeFalse();
        File.Exists(ProjectFile(DirectMcpManifest.RelativePath)).ShouldBeFalse();

        var preview = _plan.Changes.Single().Value;
        var table = (TomlTable)TomlSerializer.Deserialize<TomlTable>(preview)["mcp_servers"];
        var server = (TomlTable)table["cratis-direct"];
        server["url"].ShouldEqual($"{Origin}/mcp");
        ((TomlTable)server["http_headers"])["X-Organization"].ShouldEqual("acme");

        InstallRemote(DirectMcpScope.Project, ["codex"], "acme");
        File.ReadAllText(ProjectFile(CodexFile)).TrimEnd().ShouldEqual(preview);
        var value = new AiMcpTomlDocument(_project, CodexFile).Get("mcp_servers", "cratis-direct");
        JsonNode.DeepEquals(value, DirectMcpManifest.Read(_project).Servers.Single().Installed).ShouldBeTrue();
    }
}
