// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_a_profile_agents_list_is_malformed : given.a_corpus_with_profile_scoped_agents
{
    void Because() => _result = Sync("loose");

    [Fact] void should_install_every_agent() => Stems(".cratis/ai/agents").ShouldEqual(["alpha", "beta"]);
    [Fact] void should_warn() => _result.Warnings!.Count(warning => warning.Contains("'loose'", StringComparison.Ordinal)).ShouldEqual(1);
}
