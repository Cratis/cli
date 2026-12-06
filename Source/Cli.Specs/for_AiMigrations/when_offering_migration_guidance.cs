// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cratis.Cli.for_AiMigrations;

[Collection(CliSpecsCollection.Name)]
[PerFactSpecificationLifecycle]
public class when_offering_migration_guidance : given.a_project_and_corpus
{
    [Theory]
    [InlineData("status", 24, 1)]
    [InlineData("update", 24, 1)]
    [InlineData("status", 23, 0)]
    [InlineData("update", 23, 0)]
    public async Task should_hint_on_standard_error_without_selecting_a_profile(string command, int major, int expectedHints)
    {
        SaveSelection(Application);
        WriteProjectFile("package.json", $$$"""{"dependencies":{"@cratis/arc":"{{{major}}}.0.0"}}""");

        var result = await Run(command);

        result.ExitCode.ShouldEqual(ExitCodes.Success);
        using var output = JsonDocument.Parse(result.Output);
        output.RootElement.ValueKind.ShouldEqual(JsonValueKind.Object);
        result.Error.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length.ShouldEqual(expectedHints);
        AiCorpusSynchronizer.Status(_project).Configuration.Profiles.ShouldEqual(Application);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_exclude_migrations_from_the_interactive_profile_choices(bool featured)
    {
        var catalog = JsonNode.Parse(File.ReadAllText(CatalogPath))!;
        catalog["publicProfiles"]![0]!["featured"] = featured;
        catalog["publicProfiles"]![1]!["featured"] = featured;
        File.WriteAllText(CatalogPath, catalog.ToJsonString());

        var (choices, _) = AiInstallCommand.ProfileChoices(_corpus, AiCorpusSynchronizer.Available(_corpus).Profiles);

        choices.ShouldEqual(Application);
    }
}
