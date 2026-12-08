// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_an_update_deselects_an_agent : given.a_corpus_with_profile_scoped_agents
{
    AiStatus _status = null!;

    void Establish() => Sync("all");

    void Because()
    {
        _result = Sync("alpha");
        _status = AiCorpusSynchronizer.Status(_project);
    }

    [Fact] void should_not_report_a_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_remove_the_deselected_agent_from_every_copy() => new[] { ".cratis/ai/agents", ".cratis/ai/harnesses/pi/agents", ".cratis/ai/harnesses/opencode/agents", ".pi/agents", ".opencode/agents", ".claude/agents", ".github/agents" }.SelectMany(Stems).Distinct().ShouldEqual(["alpha"]);
    [Fact] void should_keep_the_agent_links_valid() => new[] { ".claude/agents", ".pi/agents", ".opencode/agents" }.Where(link => !Directory.Exists(Path.Combine(_project, link))).ShouldBeEmpty();
    [Fact] void should_report_no_drift() => _status.ModifiedFiles.ShouldBeEmpty();
}
