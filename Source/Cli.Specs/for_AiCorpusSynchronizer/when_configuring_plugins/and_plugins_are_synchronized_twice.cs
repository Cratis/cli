// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_plugins_are_synchronized_twice : given.a_corpus_and_a_local_plugin
{
    SyncResult _result;

    void Establish() => Install();
    void Because() => _result = Update();

    [Fact] void should_report_no_actions_the_second_time() => _result.Actions.ShouldBeEmpty();
}
