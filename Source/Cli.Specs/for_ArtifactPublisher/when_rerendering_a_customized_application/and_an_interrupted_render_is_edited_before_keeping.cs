// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher.when_rerendering_a_customized_application;

public class and_an_interrupted_render_is_edited_before_keeping : given.a_customized_application
{
    const string EditAfterInterruption = "// edited after the interruption";
    Exception? _exception;

    async Task Establish()
    {
        Edit("Program.cs", UserProgram);
        var plan = await Plan();
        var interrupted = new ArtifactPublisher(new InterruptAt(ArtifactPublicationCheckpoint.BackupsCompleted));
        await Catch.Exception(() => interrupted.Publish(Request(plan) with { Force = true }, CancellationToken.None));
        Edit("Program.cs", EditAfterInterruption);
    }

    async Task Because() => _exception = await Catch.Exception(() => Publish(true));

    [Fact] void should_refuse() => _exception.ShouldBeOfExactType<UnsafeArtifactPublication>();
    [Fact] void should_keep_the_edit() => File.ReadAllText(PathOf("Program.cs")).ShouldEqual(EditAfterInterruption);
    [Fact] void should_leave_the_recovery_pending() => ArtifactPublicationStorage.HasPendingRecovery(_destination).ShouldBeTrue();

    sealed class InterruptAt(ArtifactPublicationCheckpoint target) : IArtifactPublicationObserver
    {
        public void OnCheckpoint(ArtifactPublicationCheckpoint checkpoint)
        {
            if (checkpoint == target)
            {
                throw new SimulatedInterruption();
            }
        }
    }

    sealed class SimulatedInterruption : Exception;
}
