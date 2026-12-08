// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_ArtifactPublisher.when_rerendering_a_customized_application;

public class and_a_model_file_was_modified_with_keep_scaffold_edits : given.a_customized_application
{
    UnsafeArtifactPublication _error = null!;
    string _path = null!;

    void Establish()
    {
        _path = ArtifactPublicationStorage.ReadManifest(_destination).Artifacts.First(_ => _.Path.EndsWith(".cs", StringComparison.Ordinal) && _.Sources.Count > 0).Path;
        Edit(_path, "// user edit");
    }

    async Task Because() => _error = (await Catch.Exception(() => Publish(true))) as UnsafeArtifactPublication ?? null!;

    [Fact] void should_refuse() => _error.ShouldNotBeNull();
    [Fact] void should_not_offer_the_flag() => _error.Message.ShouldNotContain("--keep-scaffold-edits");
    [Fact] void should_keep_the_user_bytes() => File.ReadAllText(PathOf(_path)).ShouldEqual("// user edit");
}
