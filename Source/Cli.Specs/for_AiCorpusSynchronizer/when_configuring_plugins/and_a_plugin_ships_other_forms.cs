// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_ships_other_forms : given.a_corpus_and_a_local_plugin
{
    SyncResult _result;

    void Establish()
    {
        Write(Path.Combine(PluginRoot, "agents", "x.md"), "# Agent");
        Directory.CreateDirectory(Path.Combine(PluginRoot, "hooks"));
    }

    void Because() => _result = Install();

    [Fact] void should_not_install_them() => File.Exists(Managed("agents/x.md")).ShouldBeFalse();
    [Fact] void should_warn_that_only_skills_are_installed() => (_result.Warnings ?? []).ShouldContain(warning => warning.Contains("acme") && warning.Contains("agents") && warning.Contains("hooks"));
}
