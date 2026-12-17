// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_fetch_fails_before_install : given.a_corpus_and_a_local_plugin
{
    const string Ignore = "user-owned\n";
    Exception? _exception;
    string IgnorePath => Path.Combine(Cratis, ".gitignore");

    void Establish()
    {
        Directory.CreateDirectory(Path.Combine(_project, ".git"));
        Write(IgnorePath, Ignore);
        var missing = new Uri(Path.Combine(_corpus, "missing.git")).AbsoluteUri;
        WriteConfiguration($$"""[{"name":"acme","source":"{{missing}}"}]""");
    }

    void Because() => _exception = Catch.Exception(() => Install());

    [Fact] void should_refuse_the_install() => _exception.ShouldNotBeNull();
    [Fact] void should_leave_the_project_unchanged() => Directory.EnumerateFileSystemEntries(Cratis).Order(StringComparer.Ordinal).ShouldEqual([IgnorePath, ConfigurationPath]);
    [Fact] void should_not_edit_the_ignore_file() => File.ReadAllText(IgnorePath).ShouldEqual(Ignore);
}
