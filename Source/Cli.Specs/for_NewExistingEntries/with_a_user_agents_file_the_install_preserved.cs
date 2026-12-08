// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.New;

namespace Cratis.Cli.for_NewExistingEntries;

[Collection(CliSpecsCollection.Name)]
public class with_a_user_agents_file_the_install_preserved : for_AiCorpusSynchronizer.given.a_pi_corpus
{
    void Establish()
    {
        AddAdapter();
        Directory.CreateDirectory(_project);
        File.WriteAllText(Path.Combine(_project, "AGENTS.md"), "# Our own instructions");
        Commands.Ai.AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration);
        Directory.CreateDirectory(Path.Combine(_project, "CLAUDE.md"));
        File.WriteAllText(Path.Combine(_project, "CLAUDE.md", "notes.txt"), "user notes");
    }

    [Fact] void should_keep_the_user_file() => File.ReadAllText(Path.Combine(_project, "AGENTS.md")).ShouldEqual("# Our own instructions");
    [Fact] void should_admit_it() => NewExistingEntries.Admits(_project, "AGENTS.md").ShouldBeTrue();
    [Fact] void should_not_admit_a_folder_by_that_name() => NewExistingEntries.Admits(_project, "CLAUDE.md").ShouldBeFalse();
}
