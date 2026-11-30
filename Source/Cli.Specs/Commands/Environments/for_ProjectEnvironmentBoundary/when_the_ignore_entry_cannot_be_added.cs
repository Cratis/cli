// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.Environments.for_ProjectEnvironmentBoundary;

public class when_the_ignore_entry_cannot_be_added
{
    public static bool SupportsUnixModes => !OperatingSystem.IsWindows();

    [Fact(Skip = "Unix file modes are not available on Windows.", SkipUnless = nameof(SupportsUnixModes))]
    public void should_leave_the_previous_environment_selected()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var workspace = new given.a_project();
        var project = workspace.Project;
        const string Previous = "development";
        project.Save(Previous, new());
        project.Save(given.a_project.Name, new());
        project.Select(Previous);
        var previousSelection = File.ReadAllText(project.SelectionFile);
        var ignoreContents = "bin/" + Environment.NewLine;
        File.WriteAllText(workspace.IgnoreFile, ignoreContents);
        File.SetUnixFileMode(workspace.IgnoreFile, UnixFileMode.UserRead);
        var writeAccess = Catch.Exception(() =>
        {
            using var stream = File.Open(workspace.IgnoreFile, FileMode.Open, FileAccess.Write);
        });
        Assert.SkipWhen(writeAccess is null, "This user can write files without write permissions.");

        Catch.Exception(() => project.Select(given.a_project.Name)).ShouldBeOfExactType<UnauthorizedAccessException>();

        File.ReadAllText(project.SelectionFile).ShouldEqual(previousSelection);
        File.ReadAllText(workspace.IgnoreFile).ShouldEqual(ignoreContents);
    }
}
