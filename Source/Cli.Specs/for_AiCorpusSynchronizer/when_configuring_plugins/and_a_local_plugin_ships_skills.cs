// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_local_plugin_ships_skills : given.a_corpus_and_a_local_plugin
{
    SyncResult _result;

    void Because() => _result = Install();

    [Fact] void should_install_the_plugin_skill_into_the_managed_skills() => File.Exists(ManagedReview).ShouldBeTrue();
    [Fact] void should_install_the_reference_file() => File.Exists(Managed("skills/review/references/guide.md")).ShouldBeTrue();
    [Fact] void should_mark_it_with_its_plugin_source() => File.ReadAllText(ManagedReview).ShouldContain("cratis-ai-managed: plugins/acme/skills/review/SKILL.md");
    [Fact] void should_expose_it_to_claude() => File.Exists(Path.Combine(_project, ".claude", "skills", "review", "SKILL.md")).ShouldBeTrue();
    [Fact] void should_expose_it_to_pi() => File.Exists(Path.Combine(_project, ".pi", "skills", "review", "SKILL.md")).ShouldBeTrue();
    [Fact] void should_keep_the_plugins_section_as_written() => JsonNode.DeepEquals(JsonNode.Parse(File.ReadAllText(ConfigurationPath))!["plugins"], JsonNode.Parse(LocalPlugins)).ShouldBeTrue();
    [Fact]
    void should_record_the_plugin_in_the_manifest()
    {
        var plugin = Assert.Single(AiCorpusSynchronizer.Status(_project).Plugins ?? []);
        plugin.Name.ShouldEqual("acme");
        plugin.Skills.ShouldEqual<string>("review");
    }

    [Fact] void should_report_no_conflicts() => _result.Conflicts.ShouldBeEmpty();
}
