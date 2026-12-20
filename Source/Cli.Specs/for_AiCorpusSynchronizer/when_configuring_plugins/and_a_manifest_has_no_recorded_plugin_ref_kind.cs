// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_manifest_has_no_recorded_plugin_ref_kind : given.a_corpus_and_a_tagged_git_plugin
{
    void Establish()
    {
        var manifest = JsonNode.Parse(File.ReadAllText(ManifestPath))!;
        manifest["Plugins"]![0]!.AsObject().Remove("RefKind");
        File.WriteAllText(ManifestPath, manifest.ToJsonString());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_refuse_the_changed_revision_only_when_the_ref_now_resolves_to_a_tag(bool resolvesToTag)
    {
        Assert.Single(AiCorpusSynchronizer.Status(_project).Plugins!).Revision.ShouldEqual(_firstCommit);
        if (resolvesToTag) MoveTag();
        else ReplaceTagWithBranch();

        var result = Update();

        result.Conflicts.Count.ShouldEqual(resolvesToTag ? 1 : 0);
        RecordedRevision.ShouldEqual(resolvesToTag ? _firstCommit : _secondCommit);
        File.ReadAllText(ManagedReview).ShouldContain(resolvesToTag ? FirstSkill : SecondSkill);
    }
}
