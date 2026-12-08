// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_a_profile_names_an_unknown_agent : given.a_corpus_with_profile_scoped_agents
{
    void Because() => _result = Sync("ghost");

    [Fact] void should_install_the_known_agent() => Stems(".cratis/ai/agents").ShouldEqual(["alpha"]);
    [Fact] void should_warn_once_naming_the_unknown_agent() => _result.Warnings!.Count(warning => warning.Contains("'ghost'", StringComparison.Ordinal)).ShouldEqual(1);
    [Fact] void should_not_report_a_conflict() => _result.Conflicts.ShouldBeEmpty();
}
