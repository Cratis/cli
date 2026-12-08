// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_preserving_repository_skills;

public class and_no_managed_skills_are_selected : given.a_corpus_for_all_harnesses
{
    string _userLinkTarget = null!;

    void Establish()
    {
        var local = Path.Combine(_project, ".agents", "skills", "local");
        Directory.CreateDirectory(local);
        File.WriteAllText(Path.Combine(local, "SKILL.md"), "# Repository");
        Directory.CreateDirectory(Path.Combine(_project, "user-skills"));
        Directory.CreateDirectory(Path.Combine(_project, ".claude"));
        Directory.CreateSymbolicLink(Path.Combine(_project, ".claude", "skills"), "../user-skills");
        _userLinkTarget = new FileInfo(Path.Combine(_project, ".claude", "skills")).LinkTarget!;
    }

    void Because() => _result = AiCorpusSynchronizer.Synchronize(_project, _corpus, AllHarnesses with { Harnesses = ["claude", "codex"] });

    [Fact] void should_not_conflict() => _result.Conflicts.ShouldBeEmpty();
    [Fact] void should_keep_the_user_link() => new FileInfo(Path.Combine(_project, ".claude", "skills")).LinkTarget.ShouldEqual(_userLinkTarget);
    [Fact] void should_keep_the_repository_folder_untouched() => Directory.GetFileSystemEntries(Path.Combine(_project, ".agents", "skills")).Length.ShouldEqual(1);
}
