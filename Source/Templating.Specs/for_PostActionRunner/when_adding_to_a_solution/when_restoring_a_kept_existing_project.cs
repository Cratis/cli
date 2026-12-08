// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Templating.Configuration;
using Cratis.Templating.PostActions;

namespace Cratis.Templating.Specs.for_PostActionRunner.when_adding_to_a_solution;

public class when_restoring_a_kept_existing_project : Specification
{
    PostActionResult? _result;
    string _outputRoot;
    string _existingProject;

    void Establish()
    {
        _outputRoot = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "cratis-specs-restore", Guid.NewGuid().ToString("N"))).FullName;
        _existingProject = Path.Combine(_outputRoot, "App.csproj");
        File.WriteAllText(_existingProject, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
    }

    async Task Because() => _result = await Restore.RunForSpecs(
        new PostActionConfig { ActionId = "210D431B-A78B-4D2F-B762-4ED3E3EA9025" },
        new InstantiationResult("App", _outputRoot, [], [_existingProject], new Dictionary<string, string>(), [], ["App.csproj"], RestrictToCreatedFiles: true),
        isDotnetAvailable: () => true);

    [Fact] void should_not_restore_it() => _result.Message.ShouldContain("restored 0 project(s)");
}
