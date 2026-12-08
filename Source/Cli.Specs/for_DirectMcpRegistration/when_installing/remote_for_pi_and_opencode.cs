// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Direct;

namespace Cratis.Cli.for_DirectMcpRegistration.when_installing;

public class remote_for_pi_and_opencode : given.a_home_and_a_project
{
    void Because() => _plan = InstallRemote(DirectMcpScope.Project, ["pi", "opencode"]);

    [Fact]
    void should_not_register_either_client()
    {
        _plan.Unsupported.Count.ShouldEqual(2);
        _plan.NothingRegistrable.ShouldBeTrue();
        Directory.EnumerateFileSystemEntries(_project).ShouldBeEmpty();
    }
}
