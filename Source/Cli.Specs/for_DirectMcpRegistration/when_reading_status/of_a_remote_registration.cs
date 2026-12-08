// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.for_DirectMcpRegistration.when_reading_status;

public class of_a_remote_registration : given.a_home_and_a_project
{
    [Theory]
    [InlineData("claude", null)]
    [InlineData("claude", "acme")]
    [InlineData("codex", "acme")]
    void should_show_the_registered_target(string client, string? organization)
    {
        InstallRemote(DirectMcpScope.Project, [client], organization);

        var status = DirectMcpRegistration.Status(DirectMcpScope.Project, Locations, [client]).Single();

        status.State.ShouldEqual("registered");
        status.Detail.ShouldContain($"{Origin}/mcp");
        if (organization is not null) status.Detail.ShouldContain($"X-Organization: {organization}");
    }
}
