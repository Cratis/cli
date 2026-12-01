// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_the_instructions_source_was_deleted_after_an_interrupted_split : given.a_pi_corpus
{
    string _concern = null!;
    string _content = null!;

    void Establish()
    {
        Directory.CreateDirectory(Path.Combine(_project, ".cratis", "ai", "rules"));
        File.WriteAllText(Installed("project.md"), "# Project\n\n## First\n\nOne.\n\n## Second\n\nTwo.\n");
        given.a_synchronization_interrupted_after_the_first_asset.Interrupt(_project, _corpus, Configuration, "second.md");
        _concern = Path.Combine(Installed("project"), "first.md");
        _content = File.ReadAllText(_concern);
        File.Delete(Installed("project.md"));
    }

    void Because() => _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration, force: true);

    [Fact] void should_report_the_concern_that_is_now_the_only_copy() => _result.Conflicts.Single().StartsWith(".cratis/ai/rules/project/first.md ", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_keep_the_concern() => File.ReadAllText(_concern).ShouldEqual(_content);
    [Fact] void should_keep_the_journal() => File.Exists(Path.Combine(_project, ".cratis", "ai.journal.json")).ShouldBeTrue();
    [Fact] void should_not_install_anything() => File.Exists(Installed("general.md")).ShouldBeFalse();
}
