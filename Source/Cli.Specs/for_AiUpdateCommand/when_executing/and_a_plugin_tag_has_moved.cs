// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiUpdateCommand.when_executing;

[Collection(CliSpecsCollection.Name)]
public class and_a_plugin_tag_has_moved : for_AiCorpusSynchronizer.given.a_corpus_and_a_tagged_git_plugin
{
    (string Path, string Kind, string Content)[] _before;
    int _exitCode;

    void Establish()
    {
        MoveTag();
        _before = Snapshot();
    }

    async Task Because() => _exitCode = await RunUpdate();

    [Fact] void should_fail_validation() => _exitCode.ShouldEqual(ExitCodes.ValidationError);
    [Fact] void should_leave_the_project_unchanged() => Snapshot().ShouldEqual<(string Path, string Kind, string Content)>(_before);
    [Fact] void should_keep_the_installed_revision() => RecordedRevision.ShouldEqual(_firstCommit);
}
