// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublicationCheck;

public class when_checking_unmanaged_control_entries : given.a_publication_check
{
    async Task Establish()
    {
        await Publish();
        ArtifactPublicationStorage.WriteControlFile(
            _destination,
            Path.Combine(ArtifactPublicationStorage.ControlPath(_destination), "notes.txt"),
            "user owned");
        _before = Snapshot(_destination);
    }

    async Task Because() => _result = await Check();

    [Fact] void should_report_pending_recovery() => _result.RecoveryPending.ShouldBeTrue();
    [Fact] void should_not_write_anything() => Snapshot(_destination).ShouldEqual(_before);
}
