// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher.when_rerendering_a_customized_application;

public class and_a_scaffold_file_is_forced : given.a_customized_application
{
    ArtifactPublicationResult _result = null!;

    void Establish() => Edit("Program.cs", UserProgram);

    async Task Because() => _result = await Publish(false, force: true);

    [Fact] void should_replace_the_edit() => File.ReadAllText(PathOf("Program.cs")).ShouldNotEqual(UserProgram);
    [Fact] void should_keep_nothing() => _result.Receipt.Kept.ShouldBeNull();
}
