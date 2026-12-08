// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_a_deselected_agent_was_edited : given.a_corpus_with_profile_scoped_agents
{
    string _edited = null!;

    void Establish()
    {
        Sync("all");
        _edited = Path.Combine(Canonical, "beta.md");
        File.WriteAllText(_edited, "# My own beta");
    }

    void Because() => _result = Sync("alpha");

    [Fact] void should_report_the_edited_agent() => _result.Conflicts.ShouldContain("agents/beta.md");
    [Fact] void should_keep_the_edit() => File.ReadAllText(_edited).ShouldEqual("# My own beta");
}
