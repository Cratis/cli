// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_selects_a_skill_from_a_subfolder : given.a_corpus_and_a_local_plugin
{
    SyncResult _result;

    void Establish()
    {
        Write(Path.Combine(PluginRoot, "pack", "skills", "check", "SKILL.md"), "# Plugin check");
        Write(Path.Combine(PluginRoot, "pack", "skills", "check", "verification.json"), "{}");
        Write(Path.Combine(PluginRoot, "pack", "skills", "check", "evals", "task.md"), "# Eval task");
        Write(Path.Combine(PluginRoot, "pack", "skills", "check", ".git", "config"), "not a skill file");
        Write(Path.Combine(PluginRoot, "pack", "skills", "other", "SKILL.md"), "# Other skill");
        WriteConfiguration("""[{"name":"acme","source":"./tools/acme","path":"pack","skills":["check","missing"]}]""");
    }

    void Because() => _result = Install();

    [Fact] void should_install_the_selected_skill_from_the_subfolder() => File.Exists(Managed("skills/check/SKILL.md")).ShouldBeTrue();
    [Fact] void should_not_install_unselected_skills() => File.Exists(Managed("skills/other/SKILL.md")).ShouldBeFalse();
    [Fact] void should_not_install_verification_assets() => File.Exists(Managed("skills/check/verification.json")).ShouldBeFalse();
    [Fact] void should_not_install_evaluations() => Directory.Exists(Managed("skills/check/evals")).ShouldBeFalse();
    [Fact] void should_not_install_git_metadata() => Directory.Exists(Managed("skills/check/.git")).ShouldBeFalse();
    [Fact] void should_warn_for_the_unavailable_skill() => (_result.Warnings ?? []).ShouldContain(warning => warning.Contains("acme") && warning.Contains("missing"));
}
