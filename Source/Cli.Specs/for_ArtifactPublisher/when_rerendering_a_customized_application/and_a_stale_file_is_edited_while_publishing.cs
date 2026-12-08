// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher.when_rerendering_a_customized_application;

public class and_a_stale_file_is_edited_while_publishing : given.a_customized_application
{
    const string Edit = "// edited while publishing";
    Exception? _exception;

    void Establish()
    {
        // A managed artifact the model no longer plans is a stale delete, as after a project name change.
        File.WriteAllText(PathOf("Stale.cs"), "// generated");
        var manifest = ArtifactPublicationStorage.ReadManifest(_destination)!;
        ArtifactPublicationStorage.WriteDurable(
            ArtifactPublicationStorage.ManifestPath(_destination),
            ArtifactPublicationStorage.Serialize(manifest with { Artifacts = [.. manifest.Artifacts, new("Stale.cs", ArtifactPublicationStorage.Hash(PathOf("Stale.cs")))] }));
        _publisher = new(new EditAtBackupsCompleted(PathOf("Stale.cs")));
    }

    async Task Because() => _exception = await Catch.Exception(() => Publish(true));

    [Fact] void should_refuse() => _exception.ShouldBeOfExactType<UnsafeArtifactPublication>();
    [Fact] void should_keep_the_edit() => File.ReadAllText(PathOf("Stale.cs")).ShouldEqual(Edit);

    sealed class EditAtBackupsCompleted(string path) : IArtifactPublicationObserver
    {
        public void OnCheckpoint(ArtifactPublicationCheckpoint checkpoint)
        {
            if (checkpoint == ArtifactPublicationCheckpoint.BackupsCompleted)
            {
                File.WriteAllText(path, Edit);
            }
        }
    }
}
