// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_StopCommand.when_stopping;

[Collection(CliSpecsCollection.Name)]
public class with_verification_that_fails_once_then_shows_it_gone : given.a_docker_with_sandboxes
{
    int _result;

    void Establish() => InstallFailingVerification(2, "cratis-stage-aaa");

    async Task Because()
    {
        if (OperatingSystem.IsWindows()) return;
        _result = await Stop();
    }

    [Unix.Fact] void should_succeed() => _result.ShouldEqual(ExitCodes.Success);
}
