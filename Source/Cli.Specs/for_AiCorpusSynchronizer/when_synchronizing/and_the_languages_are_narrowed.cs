// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_the_languages_are_narrowed : given.a_corpus_with_skill_references
{
    SyncResult _result = null!;

    void Establish() => Synchronize("csharp", "typescript", "python");

    void Because() => _result = Synchronize("csharp");

    [Fact] void should_keep_only_the_neutral_and_remaining_language_references() => InstalledReferences().ShouldEqual("csharp-testing.md,csharp.md," + Neutral);
    [Fact] void should_report_the_removal_of_a_dropped_reference() => _result.Actions.ShouldContain("Removed skills/example-skill/references/typescript.md");
    [Fact] void should_no_longer_own_the_dropped_references() => File.ReadAllText(Path.Combine(_project, ".cratis", "ai.manifest.json")).ShouldNotContain("python.md");
    [Fact] void should_not_report_conflicts() => _result.Conflicts.ShouldBeEmpty();
}
