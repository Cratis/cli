// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_skill_has_a_cratis_skill_name : given.a_corpus_and_a_local_plugin
{
    [Theory]
    [InlineData("example")]
    [InlineData("EXAMPLE")]
    void should_install_only_the_cratis_skill(string pluginSkill)
    {
        Write(Path.Combine(PluginRoot, "skills", pluginSkill, "SKILL.md"), "# Plugin example");

        var result = Install();

        File.ReadAllText(Managed("skills/example/SKILL.md")).ShouldContain(CorpusSkill);
        Assert.Single(AiCorpusSynchronizer.Status(_project).Plugins!).Skills.ShouldEqual<string>("review");
        (result.Warnings ?? []).ShouldContain(warning => warning.Contains("acme") && warning.Contains(pluginSkill));
    }
}
