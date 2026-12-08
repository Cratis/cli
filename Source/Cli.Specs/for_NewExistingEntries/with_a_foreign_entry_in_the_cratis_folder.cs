// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.New;

namespace Cratis.Cli.for_NewExistingEntries;

[Collection(CliSpecsCollection.Name)]
public class with_a_foreign_entry_in_the_cratis_folder : for_AiCorpusSynchronizer.given.a_pi_corpus
{
    void Establish()
    {
        Commands.Ai.AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration);
        File.WriteAllText(Path.Combine(_project, ".cratis", "notes.txt"), "mine");
    }

    [Fact] void should_not_admit_the_cratis_folder() => NewExistingEntries.Admits(_project, ".cratis").ShouldBeFalse();
}
