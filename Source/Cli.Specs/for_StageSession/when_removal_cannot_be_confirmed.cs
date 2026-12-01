// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_StageSession;

[Collection(CliSpecsCollection.Name)]
public class when_removal_cannot_be_confirmed : given.a_delayed_create
{
    void Establish() => InstallDelayedCreate(removeWorks: false);

    Task Because() => AbandonStart();

    [Unix.Fact] void should_stay_cancelled() => (_error_from_start is OperationCanceledException).ShouldBeTrue();
    [Unix.Fact] void should_report_the_container_it_could_not_remove() => _error.ToString().ShouldContain(OwnedId);
    [Unix.Fact] void should_say_how_to_remove_it() => _error.ToString().ShouldContain($"docker rm -f {OwnedId}");
}
