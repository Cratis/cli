// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Templating.Configuration;
using Cratis.Templating.PostActions;

namespace Cratis.Templating.Specs.for_PostActionRunner.when_adding_references;

[Collection(TemplatingSpecsCollection.Name)]
public class and_an_unforced_run_targets_a_file_it_did_not_create : given_a_project_to_finish
{
    const string Content = "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <ItemGroup>\n    <PackageReference Include=\"Other\" Version=\"1.0.0\" />\n  </ItemGroup>\n</Project>";
    string _project = null!;

    void Establish() => _project = WriteProject(Content);

    async Task Because() => await new PostActionRunner().Run(
        new TemplateConfig { Name = "T", ShortName = "t", PostActions = [PackageReferenceAction("Some.Package")] },
        ResultFor("App.csproj") with { RestrictToCreatedFiles = true },
        new Dictionary<string, string>());

    [Fact] void should_not_edit_the_existing_file() => File.ReadAllText(_project).ShouldEqual(Content);
}
