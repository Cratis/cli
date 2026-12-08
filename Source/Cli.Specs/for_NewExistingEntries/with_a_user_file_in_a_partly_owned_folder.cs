// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.New;

namespace Cratis.Cli.for_NewExistingEntries;

[Collection(CliSpecsCollection.Name)]
public class with_a_user_file_in_a_partly_owned_folder : for_AiCorpusSynchronizer.given.a_pi_corpus
{
    void Establish()
    {
        AddAdapter();
        Commands.Ai.AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration);
        Directory.CreateDirectory(Path.Combine(_project, ".pi", "tools"));
        File.WriteAllText(Path.Combine(_project, ".pi", "tools", "Tool.csproj"), "<Project />");
    }

    [Fact] void should_not_admit_the_partly_owned_folder() => NewExistingEntries.Admits(_project, ".pi").ShouldBeFalse();
}
