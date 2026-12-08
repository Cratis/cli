// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.New;

namespace Cratis.Cli.for_NewExistingEntries;

/// <summary>Checks against a real install written by the AI synchronizer, not a hand-made imitation of one.</summary>
[Collection(CliSpecsCollection.Name)]
public class when_checking_entries : for_AiCorpusSynchronizer.given.a_pi_corpus
{
    void Establish()
    {
        Directory.CreateDirectory(Path.Combine(_project, ".git"));
        Commands.Ai.AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration);
    }

    [Theory]
    [InlineData(".git", true)]
    [InlineData("README.md", true)]
    [InlineData(".cratis", true)]
    [InlineData(".pi", true)]
    [InlineData("src", false)]
    [InlineData("settings.json", false)]
    public void should_admit_only_git_licensing_and_what_the_ai_install_wrote(string entry, bool admitted) => NewExistingEntries.Admits(_project, entry).ShouldEqual(admitted);

    [Fact]
    void should_admit_every_entry_the_real_install_left_in_the_cratis_folder() =>
        Directory.EnumerateFileSystemEntries(Path.Combine(_project, ".cratis")).Select(Path.GetFileName)
            .Where(name => !Commands.Ai.AiInstallLayout.CratisFolderEntries.Contains(name!)).ShouldBeEmpty();

    [Fact]
    void should_admit_the_cratis_folder_of_a_real_install() => NewExistingEntries.Admits(_project, ".cratis").ShouldBeTrue();
}
