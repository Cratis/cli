// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher;

public class when_recovering_a_journalless_control_directory_beside_a_manifest : given.an_artifact_publication
{
    string _staged = null!;
    Exception _error = null!;

    async Task Establish()
    {
        await Publish();
        _staged = ArtifactPublicationStorage.StagingPath(_destination, "legacy.cs");
        ArtifactPublicationStorage.WriteControlFile(_destination, _staged, "legacy staging");
    }

    async Task Because() => _error = await Catch.Exception(() => _publisher.Recover(_destination, CancellationToken.None));

    [Fact] void should_refuse_to_delete_what_no_journal_identifies() => _error.ShouldBeOfExactType<UnsafeArtifactPublication>();
    [Fact] void should_preserve_the_entry() => File.ReadAllText(_staged).ShouldEqual("legacy staging");
}
