// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher;

public class when_retrying_after_an_interruption_before_staging_completed : given.an_artifact_publication
{
    ArtifactPublicationResult _result = null!;

    async Task Establish()
    {
        var interrupted = new ArtifactPublisher(new InterruptWhenJournalWritten());
        await Catch.Exception(() => interrupted.Publish(new(_plan, _destination, false), CancellationToken.None));

        // Leave what a crash right after the journal would: the journal, plus one half-written staging file.
        var staging = Path.Combine(ArtifactPublicationStorage.ControlPath(_destination), ArtifactPublicationStorage.StagingDirectoryName);
        Directory.Delete(staging, true);
        Directory.CreateDirectory(staging);
        var first = ArtifactPublicationStorage.StagingPath(_destination, Path.GetRelativePath(_destination, FirstSourcePath()));
        Directory.CreateDirectory(Path.GetDirectoryName(first)!);
        await File.WriteAllTextAsync($"{first}.{Guid.NewGuid():N}.tmp", "partial");
    }

    async Task Because() => _result = await Publish();

    [Fact] void should_recover_the_interrupted_publication() => _result.Recovered.ShouldBeTrue();
    [Fact] void should_publish_every_artifact() => _plan.Artifacts.All(_ => File.Exists(ArtifactPath(_.RelativePath))).ShouldBeTrue();
    [Fact] void should_publish_the_manifest() => File.Exists(ArtifactPublicationStorage.ManifestPath(_destination)).ShouldBeTrue();
    [Fact] void should_remove_the_control_state() => Directory.Exists(ArtifactPublicationStorage.ControlPath(_destination)).ShouldBeFalse();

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
