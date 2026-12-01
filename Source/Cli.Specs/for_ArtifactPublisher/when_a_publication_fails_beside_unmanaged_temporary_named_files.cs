// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher;

public class when_a_publication_fails_beside_unmanaged_temporary_named_files : given.an_artifact_publication
{
    const string UserContent = "user owned";
    string[] _neighbours = null!;

    void Establish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FirstSourcePath()));
        _neighbours = [$"{FirstSourcePath()}.new", $"{ArtifactPublicationStorage.ManifestPath(_destination)}.new"];
        foreach (var neighbour in _neighbours)
        {
            File.WriteAllText(neighbour, UserContent);
        }
    }

    async Task Because()
    {
        var interrupted = new ArtifactPublisher(new InterruptAfterFirstOperation());
        await Catch.Exception(() => interrupted.Publish(new(_plan, _destination, false), CancellationToken.None));
        await _publisher.Recover(_destination, CancellationToken.None);
    }

    [Fact] void should_preserve_every_neighbouring_file() => _neighbours.All(_ => File.ReadAllText(_) == UserContent).ShouldBeTrue();
    [Fact] void should_remove_the_control_state() => Directory.Exists(ArtifactPublicationStorage.ControlPath(_destination)).ShouldBeFalse();
    [Fact] void should_not_publish_a_manifest() => File.Exists(ArtifactPublicationStorage.ManifestPath(_destination)).ShouldBeFalse();

    sealed class InterruptAfterFirstOperation : IArtifactPublicationObserver
    {
        public void OnCheckpoint(ArtifactPublicationCheckpoint checkpoint)
        {
            if (checkpoint == ArtifactPublicationCheckpoint.OperationApplied)
            {
                throw new SimulatedInterruption();
            }
        }
    }

    sealed class SimulatedInterruption : Exception;
}
