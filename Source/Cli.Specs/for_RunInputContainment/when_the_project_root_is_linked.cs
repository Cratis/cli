// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunInputContainment;

[Collection(CliSpecsCollection.Name)]
public class when_the_project_root_is_linked : given.an_onboarding_model
{
    string _projectLink;

    async Task Establish()
    {
        await UseLegalDocument("terms.md");
        await File.WriteAllTextAsync(Path.Combine(_folder, "terms.md"), Terms);
        _projectLink = Path.Combine(_outside, "project");
        if (!OperatingSystem.IsWindows()) Directory.CreateSymbolicLink(_projectLink, _project.ProjectRoot);
        DockerThatCannotRun();
    }

    async Task Because()
    {
        if (!OperatingSystem.IsWindows())
        {
            await Run(Path.Combine(_projectLink, Path.GetFileName(_folder)), "--tag", "1.2.0").WaitAsync(TimeSpan.FromSeconds(20));
        }
    }

    [Unix.Fact] void should_mount_the_projects_mail_folder_for_capture()
    {
        DockerArguments.ShouldContain($"{Path.Combine(_projectLink, ".cratis", "local", "mail")}:/run/cratis-mail");
        Directory.Exists(Path.Combine(_project.ProjectRoot, ".cratis", "local", "mail")).ShouldBeTrue();
    }
}
