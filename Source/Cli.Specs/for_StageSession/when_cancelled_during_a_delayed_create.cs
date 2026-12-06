// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_StageSession;

[Collection(CliSpecsCollection.Name)]
public class when_cancelled_during_a_delayed_create : given.a_delayed_create
{
    void Establish() => InstallDelayedCreate(removeWorks: true);

    Task Because() => AbandonStart();

    [Unix.Fact] void should_stay_cancelled() => (_error_from_start is OperationCanceledException).ShouldBeTrue();
    [Unix.Fact] void should_remove_the_container_it_created_by_its_id() => DockerArguments.ToList().IndexOf("rm").ShouldBeGreaterThan(-1);
    [Unix.Fact] void should_remove_only_that_id() => DockerArguments.SkipWhile(argument => argument != "rm").Take(3).ShouldEqual(["rm", "-f", OwnedId]);
    [Unix.Fact] void should_not_stop_anything_by_name() => DockerArguments.ShouldNotContain("stop");
    [Unix.Fact] void should_report_nothing_unresolved() => _error.ToString().ShouldNotContain(OwnedId);
}
