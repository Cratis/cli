// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_AiMigrations;

[Collection(CliSpecsCollection.Name)]
[PerFactSpecificationLifecycle]
public class when_a_saved_profile_is_no_longer_offered : given.a_project_and_corpus
{
    [Theory]
    [InlineData("update", Retired, ExitCodes.Success, true)]
    [InlineData("install", Retired, ExitCodes.Success, true)]
    [InlineData("install", Retired, ExitCodes.Success, false)]
    [InlineData("update", Unknown, ExitCodes.UnexpectedError, true)]
    [InlineData("install", Unknown, ExitCodes.ValidationError, true)]
    public async Task should_drop_only_retired_migration_profiles_with_a_warning(string command, string missing, int expected, bool includeInInstall)
    {
        SaveSelection(Application, missing);
        var profiles = includeInInstall ? $"{Application},{missing}" : Application;
        string[] selection = command == "install" ? ["--profiles", profiles, "--harnesses", "pi", "--languages", "csharp"] : [];

        var result = await Run([command, .. selection]);

        result.ExitCode.ShouldEqual(expected);
        if (expected == ExitCodes.Success)
        {
            AiCorpusSynchronizer.Status(_project).Configuration.Profiles.ShouldEqual(Application);
            using var document = JsonDocument.Parse(result.Output);
            document.RootElement.GetProperty("warnings").EnumerateArray().Any(warning => warning.GetString()!.Contains(missing, StringComparison.Ordinal)).ShouldBeTrue();
        }
        else
        {
            AiCorpusSynchronizer.Status(_project).Configuration.Profiles.ShouldEqual(Application, missing);
        }
    }
}
