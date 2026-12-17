// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_configuring_plugins;

public class and_a_plugin_fetch_fails_before_install : given.a_corpus_and_a_local_plugin
{
    const string Ignore = "user-owned\n";
    Exception? _exception;
    string[] _paths;
    string _configuration;
    string IgnorePath => Path.Combine(Cratis, ".gitignore");

    void Establish()
    {
        Directory.CreateDirectory(Path.Combine(_project, ".git"));
        Write(IgnorePath, Ignore);
        var missing = new Uri(Path.Combine(_corpus, "missing.git")).AbsoluteUri;
        WriteConfiguration($$"""[{"name":"acme","source":"{{missing}}"}]""");
        _paths = Snapshot();
        _configuration = File.ReadAllText(ConfigurationPath);
    }

    void Because() => _exception = Catch.Exception(() => Install());

    [Fact] void should_refuse_the_install() => _exception.ShouldNotBeNull();
    [Fact] void should_leave_the_project_unchanged() => Snapshot().ShouldEqual(_paths);
    [Fact] void should_not_edit_the_ignore_file() => File.ReadAllText(IgnorePath).ShouldEqual(Ignore);
    [Fact] void should_not_edit_the_configuration() => File.ReadAllText(ConfigurationPath).ShouldEqual(_configuration);

    string[] Snapshot() => [.. Directory.EnumerateFileSystemEntries(_project, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];
}
