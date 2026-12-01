// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_the_instructions_split_was_interrupted_before_the_first_concern : given.a_pi_corpus
{
    string _concerns = null!;
    bool _onlyTheEmptyFolderWasLeft;

    void Establish()
    {
        Directory.CreateDirectory(Path.Combine(_project, ".cratis", "ai", "rules"));
        File.WriteAllText(Installed("project.md"), "# Project\n\n## First\n\nOne.\n\n## Second\n\nTwo.\n");
        _concerns = Installed("project");
        given.a_synchronization_interrupted_after_the_first_asset.Interrupt(_project, _corpus, Configuration, "first.md");
        Directory.CreateDirectory(_concerns);
        _onlyTheEmptyFolderWasLeft = !Directory.EnumerateFileSystemEntries(_concerns).Any();
    }

    void Because() => _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration);

    [Fact] void should_have_been_interrupted_with_an_empty_concerns_folder() => _onlyTheEmptyFolderWasLeft.ShouldBeTrue();
    [Fact] void should_report_no_conflicts() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_split_the_instructions_again() => Directory.GetFiles(_concerns).Select(Path.GetFileName).Order().ShouldContainOnly("first.md", "second.md");
    [Fact] void should_replace_the_instructions_with_the_index() => File.ReadAllText(Installed("project.md")).ShouldContain("project/second.md");
}
