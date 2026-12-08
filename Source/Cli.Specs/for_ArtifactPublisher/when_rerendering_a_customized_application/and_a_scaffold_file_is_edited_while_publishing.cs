// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher.when_rerendering_a_customized_application;

public class and_a_scaffold_file_is_edited_while_publishing : given.a_customized_application
{
    const string EditWhilePublishing = "// edited while publishing";
    Exception? _exception;

    void Establish()
    {
        // A deleted scaffold file is re-created by the render, so it is a scheduled scaffold write.
        File.Delete(PathOf("Program.cs"));
        _publisher = new(new EditAtBackupsCompleted(PathOf("Program.cs"), EditWhilePublishing));
    }

    async Task Because() => _exception = await Catch.Exception(() => Publish(true));

    [Fact] void should_refuse() => _exception.ShouldBeOfExactType<UnsafeArtifactPublication>();
    [Fact] void should_keep_the_edit() => File.ReadAllText(PathOf("Program.cs")).ShouldEqual(EditWhilePublishing);
    [Fact] void should_leave_no_recovery_pending() => ArtifactPublicationStorage.HasPendingRecovery(_destination).ShouldBeFalse();

    sealed class EditAtBackupsCompleted(string path, string content) : IArtifactPublicationObserver
    {
        public void OnCheckpoint(ArtifactPublicationCheckpoint checkpoint)
        {
            if (checkpoint == ArtifactPublicationCheckpoint.BackupsCompleted)
            {
                File.WriteAllText(path, content);
            }
        }
    }
}
