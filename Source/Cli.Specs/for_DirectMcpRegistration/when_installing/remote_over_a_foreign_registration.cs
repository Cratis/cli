// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.for_DirectMcpRegistration.when_installing;

public class remote_over_a_foreign_registration : given.a_home_and_a_project
{
    const string Original = """{"mcpServers":{"cratis-direct":{"type":"http","url":"https://other.example/mcp"}}}""";
    string _file;

    void Establish()
    {
        _file = ProjectFile(".mcp.json");
        Write(_file, Original);
    }

    void Because() => _plan = InstallRemote(DirectMcpScope.Project, ["claude"]);

    [Fact]
    void should_refuse_to_claim_a_registration_owned_by_the_user()
    {
        _plan.Conflicts.Count.ShouldEqual(1);
        File.ReadAllText(_file).ShouldEqual(Original);
        File.Exists(ProjectFile(DirectMcpManifest.RelativePath)).ShouldBeFalse();
    }
}
