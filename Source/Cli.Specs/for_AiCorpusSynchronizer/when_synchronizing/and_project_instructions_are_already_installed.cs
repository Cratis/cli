// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_AiCorpusSynchronizer.when_synchronizing;

public class and_project_instructions_are_already_installed : given.a_pi_corpus
{
    const string GeneralRules = ".cratis/ai/rules/general.md";
    const string LegacyIndex = "# Project\n\n## Project concerns\n\n" +
        "Read every concern below before working in this repository. Together they are the project-owned instructions and override conflicting shared guidance.\n\n" +
        "- [Conventions](.cratis/ai/rules/project/conventions.md)\n";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_update_a_generated_index_without_taking_ownership_of_project_instructions(bool generatedIndex)
    {
        Directory.CreateDirectory(Path.Combine(_project, ".cratis"));
        File.WriteAllText(Path.Combine(_project, ".cratis", "PROJECT.md"), "# Project\n\n## Conventions\n\nLocal guidance\n");
        AiCorpusSynchronizer.Synchronize(_project, _corpus, Configuration).Conflicts.ShouldBeEmpty();
        var manifest = InstalledManifest;
        var index = Installed("project.md");
        var concern = Installed("project/conventions.md");
        var concernContent = File.ReadAllText(concern);
        var original = generatedIndex ? LegacyIndex : "# Custom project index\n\n- [Conventions](.cratis/ai/rules/project/conventions.md)\n";
        File.WriteAllText(index, original);

        var configuration = AiCorpusSynchronizer.ReadConfiguration(_project);
        AiCorpusSynchronizer.Status(_project).ModifiedFiles.ShouldBeEmpty();
        AiCorpusSynchronizer.Synchronize(_project, _corpus, configuration, dryRun: true).Conflicts.ShouldBeEmpty();
        File.ReadAllText(index).ShouldEqual(original);
        AiCorpusSynchronizer.Synchronize(_project, _corpus, configuration).Conflicts.ShouldBeEmpty();

        var updated = File.ReadAllText(Path.Combine(_project, "AGENTS.md"));
        if (generatedIndex)
        {
            var lines = updated.Split('\n', 3);
            lines[0].ShouldContain(GeneralRules);
            lines[2].ShouldEqual(original);
        }
        else
        {
            updated.ShouldEqual(original);
        }

        InstalledManifest.ShouldEqual(manifest);
        AiCorpusSynchronizer.Status(_project).ModifiedFiles.ShouldBeEmpty();
        AiCorpusSynchronizer.Synchronize(_project, _corpus, configuration).Conflicts.ShouldBeEmpty();
        File.ReadAllText(index).ShouldEqual(updated);
        InstalledManifest.ShouldEqual(manifest);
        AiCorpusSynchronizer.Uninstall(_project).Conflicts.ShouldBeEmpty();
        File.Exists(Path.Combine(_project, "AGENTS.md")).ShouldBeFalse();
        File.ReadAllText(index).ShouldEqual(updated);
        File.ReadAllText(concern).ShouldEqual(concernContent);
    }
}
