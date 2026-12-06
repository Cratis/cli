// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher;

public class when_recovering_with_a_leftover_legacy_temporary_file : given.an_artifact_publication
{
    bool _recovered;

    async Task Establish()
    {
        var interrupted = new ArtifactPublisher(new InterruptWhenJournalWritten());
        await Catch.Exception(() => interrupted.Publish(new(_plan, _destination, false), CancellationToken.None));

        // An earlier CLI could crash mid-write and leave '<file>.new' beside a journal-identified path.
        await File.WriteAllTextAsync($"{ArtifactPublicationStorage.JournalPath(_destination)}.new", "partial");
        await File.WriteAllTextAsync($"{ArtifactPublicationStorage.StagingPath(_destination, Path.GetRelativePath(_destination, FirstSourcePath()))}.new", "partial");
    }

    async Task Because() => _recovered = await _publisher.Recover(_destination, CancellationToken.None);

    [Fact] void should_recover() => _recovered.ShouldBeTrue();
    [Fact] void should_remove_the_control_state() => Directory.Exists(ArtifactPublicationStorage.ControlPath(_destination)).ShouldBeFalse();
    [Fact] void should_not_publish_a_manifest() => File.Exists(ArtifactPublicationStorage.ManifestPath(_destination)).ShouldBeFalse();

    sealed class InterruptWhenJournalWritten : IArtifactPublicationObserver
    {
        public void OnCheckpoint(ArtifactPublicationCheckpoint checkpoint)
        {
            if (checkpoint == ArtifactPublicationCheckpoint.JournalWritten)
            {
                throw new SimulatedInterruption();
            }
        }
    }

    sealed class SimulatedInterruption : Exception;
}
