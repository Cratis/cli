// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.New;

namespace Cratis.Cli.for_NewExistingEntries;

[Collection(CliSpecsCollection.Name)]
public class with_a_managed_link_replaced_by_a_real_folder : for_AiCorpusSynchronizer.given.a_pi_corpus
{
    string _link = null!;

    void Establish()
    {
        AddAdapter();
        Commands.Ai.AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration);
        _link = Path.Combine(_project, ".pi", "agents");
        Directory.Delete(_link);
        Directory.CreateDirectory(_link);
        File.WriteAllText(Path.Combine(_link, "Tool.csproj"), "<Project />");
    }

    [Fact] void should_not_admit_the_folder() => NewExistingEntries.Admits(_project, ".pi").ShouldBeFalse();
}
