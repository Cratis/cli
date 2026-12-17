// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_skill_has_a_cratis_skill_name : given.a_corpus_and_a_local_plugin
{
    SyncResult _result;

    void Establish() => Write(Path.Combine(PluginRoot, "skills", "example", "SKILL.md"), "# Plugin example");
    void Because() => _result = Install();

    [Fact] void should_keep_the_cratis_skill() => File.ReadAllText(Managed("skills/example/SKILL.md")).ShouldContain(CorpusSkill);
    [Fact] void should_warn_about_the_skipped_skill() => (_result.Warnings ?? []).ShouldContain(warning => warning.Contains("acme") && warning.Contains("example"));
}
