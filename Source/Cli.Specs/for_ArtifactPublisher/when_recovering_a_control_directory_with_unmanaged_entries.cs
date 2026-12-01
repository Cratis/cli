// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher;

public class when_recovering_a_control_directory_with_unmanaged_entries : given.an_artifact_publication
{
    const string UserContent = "user owned";
    string _unmanaged = null!;
    string _modified = null!;
    Exception _error = null!;

    async Task Establish()
    {
        await Publish();
        _modified = await File.ReadAllTextAsync(ArtifactPublicationStorage.ManifestPath(_destination));
        var interrupted = new ArtifactPublisher(new InterruptAfterBackups());
        await Catch.Exception(() => interrupted.Publish(new(_plan, _destination, true), CancellationToken.None));
        _unmanaged = Path.Combine(ArtifactPublicationStorage.ControlPath(_destination), ArtifactPublicationStorage.StagingDirectoryName, "nested", "notes.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(_unmanaged)!);
        await File.WriteAllTextAsync(_unmanaged, UserContent);
    }

    async Task Because() => _error = await Catch.Exception(() => _publisher.Recover(_destination, CancellationToken.None));

    [Fact] void should_refuse_to_recover() => _error.ShouldBeOfExactType<UnsafeArtifactPublication>();
    [Fact] void should_preserve_the_unmanaged_entry() => File.ReadAllText(_unmanaged).ShouldEqual(UserContent);
    [Fact] void should_preserve_the_journal() => File.Exists(ArtifactPublicationStorage.JournalPath(_destination)).ShouldBeTrue();
    [Fact] void should_preserve_the_manifest() => File.ReadAllText(ArtifactPublicationStorage.ManifestPath(_destination)).ShouldEqual(_modified);

    sealed class InterruptAfterBackups : IArtifactPublicationObserver
    {
        public void OnCheckpoint(ArtifactPublicationCheckpoint checkpoint)
        {
            if (checkpoint == ArtifactPublicationCheckpoint.BackupsCompleted)
            {
                throw new SimulatedInterruption();
            }
        }
    }

    sealed class SimulatedInterruption : Exception;
}
