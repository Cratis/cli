// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_profiles_select_agents : given.a_corpus_with_profile_scoped_agents
{
    [Theory]
    [InlineData("none", "")]
    [InlineData("alpha", "alpha")]
    [InlineData("alpha,beta", "alpha,beta")]
    [InlineData("none,all", "alpha,beta")]
    [InlineData("bundle", "alpha,beta")]
    [InlineData("strict", "alpha,beta")]
    [InlineData("all", "alpha,beta")]
    [InlineData("loose", "alpha,beta")]
    public void should_install_the_union_of_the_named_agents_everywhere(string profiles, string expected)
    {
        Sync(profiles.Split(','));
        var stems = expected.Length == 0 ? [] : expected.Split(',');
        var installed = new[] { ".cratis/ai/agents", ".pi/agents", ".opencode/agents", ".claude/agents", ".github/agents" }.Select(Stems).ToArray();
        installed.ShouldEqual([stems, stems, stems, stems, stems]);
    }

    [Fact]
    public void should_leave_no_agent_files_or_links_when_none_are_named()
    {
        Sync("none");
        new[] { ".cratis/ai/agents", ".cratis/ai/harnesses/pi/agents", ".cratis/ai/harnesses/opencode/agents", ".claude/agents", ".github/agents", ".pi/agents", ".opencode/agents" }.Where(Occupied).ShouldBeEmpty();
    }
}
