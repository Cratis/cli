// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher.when_rerendering_a_customized_application;

public class and_a_scaffold_file_was_modified : given.a_customized_application
{
    UnsafeArtifactPublication _error = null!;

    void Establish() => Edit("Program.cs", UserProgram);

    async Task Because() => _error = (await Catch.Exception(() => Publish(false))) as UnsafeArtifactPublication ?? null!;

    [Fact] void should_refuse() => _error.ShouldNotBeNull();
    [Fact] void should_keep_the_existing_refusal_text_first() => _error.Message.StartsWith("Managed artifact 'Program.cs' was modified by the user; pass --force to replace it.", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_name_the_flag_in_the_refusal() => _error.Message.ShouldContain("--keep-scaffold-edits");
    [Fact] void should_name_the_real_modules() => _error.Guidance.ShouldContain("--scope Projects");
    [Fact] void should_say_where_edits_belong() => _error.Guidance.ShouldContain("Customizations/Program.cs");
    [Fact] void should_mention_local_settings() => _error.Guidance.ShouldContain("appsettings.Development.json");
    [Fact] void should_keep_the_user_bytes() => File.ReadAllText(PathOf("Program.cs")).ShouldEqual(UserProgram);
}
