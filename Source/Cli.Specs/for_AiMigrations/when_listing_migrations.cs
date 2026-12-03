// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_AiMigrations;

[Collection(CliSpecsCollection.Name)]
[PerFactSpecificationLifecycle]
public class when_listing_migrations : given.a_project_and_corpus
{
    [Theory]
    [InlineData("Source/App.csproj", "<Project><ItemGroup><PackageReference Include='cratis.arc' Version='24.1.0' /></ItemGroup></Project>", true)]
    [InlineData("Source/App.csproj", "<Project><ItemGroup><PackageVersion Include='Cratis' Version='24.0.0' /></ItemGroup></Project>", true)]
    [InlineData("Directory.Packages.props", "<Project><ItemGroup><PackageVersion Include='Cratis.Arc'><Version>24.0.0-preview.1</Version></PackageVersion></ItemGroup></Project>", true)]
    [InlineData("Client/package.json", """{"dependencies":{"@cratis/arc":"^24.1.0"}}""", true)]
    [InlineData("Client/package.json", """{"devDependencies":{"@cratis/arc":"~24.0.0"}}""", true)]
    [InlineData("Client/package.json", """{"dependencies":{"@cratis/arc":"23.0.0"}}""", false)]
    [InlineData("Client/package.json", """{"peerDependencies":{"@cratis/arc":"24.0.0"}}""", false)]
    [InlineData("node_modules/other/package.json", """{"dependencies":{"@cratis/arc":"24.0.0"}}""", false)]
    public async Task should_mark_only_a_profile_whose_package_matches_the_starting_major(string path, string content, bool relevant)
    {
        WriteProjectFile(path, content);

        var result = await Run("migrations", "list");

        result.ExitCode.ShouldEqual(ExitCodes.Success);
        using var document = JsonDocument.Parse(result.Output);
        var found = document.RootElement.EnumerateArray().ToDictionary(profile => profile.GetProperty("id").GetString()!, profile => profile.GetProperty("relevant").GetBoolean(), StringComparer.Ordinal);
        found.Keys.Order(StringComparer.Ordinal).ShouldEqual(Arc, NextArc, Chronicle);
        found[Arc].ShouldEqual(relevant);
        found[NextArc].ShouldBeFalse();
        found[Chronicle].ShouldBeFalse();
    }
}
