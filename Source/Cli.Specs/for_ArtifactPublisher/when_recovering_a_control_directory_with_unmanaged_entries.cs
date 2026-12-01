// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher;

public class when_recovering_a_control_directory_with_unmanaged_entries : given.an_artifact_publication
{
    const string UserContent = "user owned";
    const string EditedArtifact = "edited after the interruption";
    const string EditedManifest = "{\"edited\":\"after the interruption\"}";
    string _unmanaged = null!;
    string _journal = null!;
    string _backup = null!;
    Exception _error = null!;

    async Task Establish()
    {
        await Publish();
        await File.WriteAllTextAsync(FirstSourcePath(), "modified before force");
        var interrupted = new ArtifactPublisher(new InterruptAfterBackups());
        await Catch.Exception(() => interrupted.Publish(new(_plan, _destination, true), CancellationToken.None));
        _unmanaged = Path.Combine(ArtifactPublicationStorage.ControlPath(_destination), ArtifactPublicationStorage.StagingDirectoryName, "nested", "notes.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(_unmanaged)!);
        await File.WriteAllTextAsync(_unmanaged, UserContent);

        // Differ from what the journal and backups would restore, so a rollback would be visible.
        await File.WriteAllTextAsync(FirstSourcePath(), EditedArtifact);
        await File.WriteAllTextAsync(ArtifactPublicationStorage.ManifestPath(_destination), EditedManifest);
        _journal = await File.ReadAllTextAsync(ArtifactPublicationStorage.JournalPath(_destination));
        _backup = await File.ReadAllTextAsync(ArtifactPublicationStorage.BackupPath(_destination, Path.GetRelativePath(_destination, FirstSourcePath())));
    }

    async Task Because() => _error = await Catch.Exception(() => _publisher.Recover(_destination, CancellationToken.None));

    [Fact] void should_refuse_to_recover() => _error.ShouldBeOfExactType<UnsafeArtifactPublication>();
    [Fact] void should_have_a_backup_that_differs_from_the_target() => _backup.ShouldNotEqual(EditedArtifact);
    [Fact] void should_not_restore_the_target() => File.ReadAllText(FirstSourcePath()).ShouldEqual(EditedArtifact);
    [Fact] void should_not_restore_the_manifest() => File.ReadAllText(ArtifactPublicationStorage.ManifestPath(_destination)).ShouldEqual(EditedManifest);
    [Fact] void should_preserve_the_unmanaged_entry() => File.ReadAllText(_unmanaged).ShouldEqual(UserContent);
    [Fact] void should_preserve_the_journal() => File.ReadAllText(ArtifactPublicationStorage.JournalPath(_destination)).ShouldEqual(_journal);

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
