// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

[Collection(CliSpecsCollection.Name)]
public class and_a_plugin_tag_is_replaced_by_a_branch : given.a_corpus_and_a_tagged_git_plugin
{
    void Establish()
    {
        ReplaceTagWithBranch();

        // Simulate a checkout with committed managed content but no local journal infrastructure.
        InitializeProjectRepository();
        File.Delete(Path.Combine(_project, AiSyncJournal.LockPath));
    }

    [Theory]
    [InlineData(false, ExitCodes.ValidationError)]
    [InlineData(true, ExitCodes.Success)]
    async Task should_install_the_branch_only_when_accepted(bool acceptMovedTags, int expectedExitCode)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var manifest = await File.ReadAllTextAsync(ManifestPath, cancellationToken);
        var skill = await File.ReadAllTextAsync(ManagedReview, cancellationToken);

        var code = await RunUpdate(acceptMovedTags ? ["--accept-moved-tags"] : []);

        code.ShouldEqual(expectedExitCode);
        if (acceptMovedTags)
        {
            RecordedRevision.ShouldEqual(_secondCommit);
            RecordedPlugin.RefKind.ShouldEqual("branch");
            (await File.ReadAllTextAsync(ManagedReview, cancellationToken)).ShouldContain(SecondSkill);
        }
        else
        {
            (await File.ReadAllTextAsync(ManifestPath, cancellationToken)).ShouldEqual(manifest);
            (await File.ReadAllTextAsync(ManagedReview, cancellationToken)).ShouldEqual(skill);
            File.Exists(Path.Combine(_project, AiSyncJournal.IgnorePath)).ShouldBeFalse();
        }
    }
}
