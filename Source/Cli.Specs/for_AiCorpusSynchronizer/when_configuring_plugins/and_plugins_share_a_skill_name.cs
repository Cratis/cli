// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_plugins_share_a_skill_name : given.a_corpus_and_a_local_plugin
{
    SyncResult _result;

    void Establish()
    {
        Write(Path.Combine(_project, "tools", "second", "skills", "review", "SKILL.md"), "# Second review");
        WriteConfiguration("""[{"name":"acme","source":"./tools/acme"},{"name":"second","source":"./tools/second"}]""");
    }

    void Because() => _result = Install();

    [Fact] void should_keep_the_first_plugin_skill() => File.ReadAllText(ManagedReview).ShouldContain("# Plugin review");
    [Fact] void should_warn_about_the_skipped_skill() => (_result.Warnings ?? []).ShouldContain(warning => warning.Contains("second") && warning.Contains("review"));
}
