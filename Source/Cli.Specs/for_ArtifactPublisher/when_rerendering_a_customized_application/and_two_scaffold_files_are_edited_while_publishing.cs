// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher.when_rerendering_a_customized_application;

public class and_two_scaffold_files_are_edited_while_publishing : given.a_customized_application
{
    const string ProgramEdit = "// program edited while publishing";
    const string ProjectEdit = "<!-- project edited while publishing -->";
    Exception? _exception;
    string _project = string.Empty;

    void Establish()
    {
        _project = Directory.EnumerateFiles(_destination, "*.csproj", SearchOption.AllDirectories).First();
        File.Delete(PathOf("Program.cs"));
        File.Delete(_project);
        _publisher = new(new EditBoth(PathOf("Program.cs"), _project));
    }

    async Task Because() => _exception = await Catch.Exception(() => Publish(true));

    [Fact] void should_refuse() => _exception.ShouldBeOfExactType<UnsafeArtifactPublication>();
    [Fact] void should_keep_the_first_edit() => File.ReadAllText(PathOf("Program.cs")).ShouldEqual(ProgramEdit);
    [Fact] void should_keep_the_second_edit() => File.ReadAllText(_project).ShouldEqual(ProjectEdit);
    [Fact] void should_leave_no_recovery_pending() => ArtifactPublicationStorage.HasPendingRecovery(_destination).ShouldBeFalse();

    sealed class EditBoth(string program, string project) : IArtifactPublicationObserver
    {
        public void OnCheckpoint(ArtifactPublicationCheckpoint checkpoint)
        {
            if (checkpoint == ArtifactPublicationCheckpoint.BackupsCompleted)
            {
                File.WriteAllText(program, ProgramEdit);
                File.WriteAllText(project, ProjectEdit);
            }
        }
    }
}
