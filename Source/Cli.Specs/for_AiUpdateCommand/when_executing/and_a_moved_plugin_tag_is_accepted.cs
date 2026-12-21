// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiUpdateCommand.when_executing;

[Collection(CliSpecsCollection.Name)]
public class and_a_moved_plugin_tag_is_accepted : for_AiCorpusSynchronizer.given.a_corpus_and_a_tagged_git_plugin
{
    int _exitCode;

    void Establish() => MoveTag();

    async Task Because() => _exitCode = await RunUpdate("--accept-moved-tags");

    [Fact] void should_succeed() => _exitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_record_the_new_revision() => RecordedRevision.ShouldEqual(_secondCommit);
}
