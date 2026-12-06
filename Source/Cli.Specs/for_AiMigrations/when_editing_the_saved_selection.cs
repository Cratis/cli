// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Cli.for_AiMigrations;

[Collection(CliSpecsCollection.Name)]
[PerFactSpecificationLifecycle]
public class when_editing_the_saved_selection : given.a_project_and_corpus
{
    [Theory]
    [InlineData("add", Arc + "," + Chronicle + "," + Arc, NextArc, NextArc + "," + Arc + "," + Chronicle)]
    [InlineData("remove", Arc + "," + Chronicle, Arc + "," + NextArc + "," + Chronicle, NextArc)]
    [InlineData("remove", "--all", Arc + "," + Chronicle, "")]
    public async Task should_change_only_the_migration_selection(string command, string arguments, string previous, string expected)
    {
        SaveSelection([Application, .. previous.Split(',')]);
        var expectedDocument = SavedDocument();
        string[] expectedProfiles = [Application, .. expected.Split(',', StringSplitOptions.RemoveEmptyEntries)];
        expectedDocument["profiles"] = new JsonArray([.. expectedProfiles.Select(id => (JsonNode?)JsonValue.Create(id))]);

        var result = await Run(["migrations", command, .. arguments.Split(',')]);

        result.ExitCode.ShouldEqual(ExitCodes.Success);
        JsonNode.DeepEquals(SavedDocument(), expectedDocument).ShouldBeTrue();
        AiCorpusSynchronizer.Status(_project).SourceRevision.ShouldEqual(AiCorpusSynchronizer.Revision(_corpus));
    }

    [Theory]
    [InlineData("add", Application)]
    [InlineData("remove", Application)]
    [InlineData("add", Retired)]
    [InlineData("add", "")]
    [InlineData("remove", "")]
    [InlineData("remove", "--all," + Arc)]
    public async Task should_reject_invalid_usage_without_changing_the_selection(string command, string arguments)
    {
        SaveSelection(Application, Arc);
        var cancellation = TestContext.Current.CancellationToken;
        var previous = await File.ReadAllTextAsync(ConfigurationPath, cancellation);

        var result = await Run(["migrations", command, .. arguments.Split(',', StringSplitOptions.RemoveEmptyEntries)]);

        result.ExitCode.ShouldEqual(ExitCodes.ValidationError);
        JsonNode.Parse(result.Error)!["error"]!.GetValue<string>().ShouldEqual(ExitCodes.ValidationErrorCode);
        (await File.ReadAllTextAsync(ConfigurationPath, cancellation)).ShouldEqual(previous);
    }
}
