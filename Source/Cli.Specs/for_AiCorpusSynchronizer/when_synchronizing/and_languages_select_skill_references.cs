// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_languages_select_skill_references : given.a_corpus_with_skill_references
{
    [Theory]
    [InlineData("csharp", "csharp-testing.md,csharp.md," + Neutral)]
    [InlineData("csharp,kotlin", "csharp-testing.md,csharp.md,goals.md,kotlin-coroutines.md,overview.md")]
    [InlineData("typescript", Neutral + ",typescript.md")]
    [InlineData("react", Neutral + ",typescript.md")]
    [InlineData("go", Neutral)]
    [InlineData("", Everything)]
    public void should_install_the_neutral_references_and_those_of_the_selected_languages(string languages, string expected)
    {
        Synchronize(languages.Split(',', StringSplitOptions.RemoveEmptyEntries));

        InstalledReferences().ShouldEqual(expected);
    }
}
