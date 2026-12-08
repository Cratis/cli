// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher.when_rerendering_a_customized_application;

public class and_a_scaffold_file_was_modified_with_keep_scaffold_edits : given.a_customized_application
{
    ArtifactPublicationResult _result = null!;
    ManagedArtifact _before = null!;

    void Establish()
    {
        Edit("Program.cs", UserProgram);
        _before = ArtifactPublicationStorage.ReadManifest(_destination).Artifacts.Single(_ => _.Path == "Program.cs");
        ChangeModel();
    }

    async Task Because() => _result = await Publish(true);

    [Fact] void should_write_the_model_change() => _result.Written.ShouldBeGreaterThan(0);
    [Fact] void should_keep_the_user_bytes() => File.ReadAllText(PathOf("Program.cs")).ShouldEqual(UserProgram);
    [Fact] void should_report_one_kept_verdict() => _result.Receipt.Kept!.Select(_ => (_.Path, _.Kind)).ShouldContainOnly([("Program.cs", "kept")]);
    [Fact] void should_not_report_the_kept_file_as_a_change() => _result.Receipt.Changes.ShouldNotContain(_ => _.Path == "Program.cs");
    [Fact] void should_keep_the_previous_manifest_entry() => ArtifactPublicationStorage.ReadManifest(_destination).Artifacts.Single(_ => _.Path == "Program.cs").Sha256.ShouldEqual(_before.Sha256);
}
