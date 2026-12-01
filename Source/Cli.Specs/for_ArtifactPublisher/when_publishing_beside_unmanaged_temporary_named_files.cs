// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher;

public class when_publishing_beside_unmanaged_temporary_named_files : given.an_artifact_publication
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

    async Task Because() => await Publish();

    [Fact] void should_preserve_every_neighbouring_file() => _neighbours.All(_ => File.ReadAllText(_) == UserContent).ShouldBeTrue();
    [Fact] void should_publish_the_manifest() => File.Exists(ArtifactPublicationStorage.ManifestPath(_destination)).ShouldBeTrue();
    [Fact] void should_publish_the_artifact() => File.Exists(FirstSourcePath()).ShouldBeTrue();
    [Fact] void should_remove_the_control_state() => Directory.Exists(ArtifactPublicationStorage.ControlPath(_destination)).ShouldBeFalse();
}
