// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_the_instructions_split_was_interrupted : given.a_pi_corpus
{
    const string Instructions = "# Project\n\n## First\n\nOne.\n\n## Second\n\nTwo.\n";
    string _concerns = null!;
    bool _onlyTheFirstConcernWasWritten;

    void Establish()
    {
        Directory.CreateDirectory(Path.Combine(_project, ".cratis", "ai", "rules"));
        File.WriteAllText(Installed("project.md"), Instructions);
        _concerns = Installed("project");
        given.a_synchronization_interrupted_after_the_first_asset.Interrupt(_project, _corpus, Configuration, "second.md");
        _onlyTheFirstConcernWasWritten = File.Exists(Path.Combine(_concerns, "first.md")) && File.ReadAllText(Installed("project.md")) == Instructions;
    }

    void Because() => _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration);

    [Fact] void should_have_been_interrupted_during_the_split() => _onlyTheFirstConcernWasWritten.ShouldBeTrue();
    [Fact] void should_report_no_conflicts() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_write_every_concern() => Directory.GetFiles(_concerns).Select(Path.GetFileName).Order().ShouldContainOnly("first.md", "second.md");
    [Fact] void should_replace_the_instructions_with_the_index() => File.ReadAllText(Installed("project.md")).ShouldContain("project/second.md");
}
