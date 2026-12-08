// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.for_DirectMcpRegistration.when_uninstalling;

public class a_remote_codex_registration : given.a_home_and_a_project
{
    const string CodexFile = ".codex/config.toml";
    const string Original = "model = 'my-model'\n";

    void Establish()
    {
        Write(ProjectFile(CodexFile), Original);
        InstallRemote(DirectMcpScope.Project, ["codex"], "acme");
    }

    void Because() => _plan = Uninstall(DirectMcpScope.Project, "codex");

    [Fact]
    void should_remove_the_server_and_its_headers_without_removing_the_users_settings()
    {
        _plan.Changes.Single().Action.ShouldEqual("remove");
        new AiMcpTomlDocument(_project, CodexFile).Contains("mcp_servers", "cratis-direct").ShouldBeFalse();
        File.ReadAllText(ProjectFile(CodexFile)).ShouldContain(Original);
        File.Exists(ProjectFile(DirectMcpManifest.RelativePath)).ShouldBeFalse();
    }
}
