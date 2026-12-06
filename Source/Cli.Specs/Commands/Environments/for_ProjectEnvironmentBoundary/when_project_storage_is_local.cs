// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Environments;

namespace Cratis.Cli.Commands.Environments.for_ProjectEnvironmentBoundary;

public class when_project_storage_is_local
{
    public static bool SupportsUnixModes => !OperatingSystem.IsWindows();

    [Fact]
    public void should_round_trip_environments_and_keep_existing_ignore_entries()
    {
        using var workspace = new given.a_project();
        var project = workspace.Project;
        const string Name = given.a_project.Name;
        var ignoreContents = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble().Concat(Encoding.UTF8.GetBytes("bin/")).ToArray();
        File.WriteAllBytes(workspace.IgnoreFile, ignoreContents);
        project.Save(Name, new());
        var updated = new EnvironmentDocument();
        updated.Config.Add("greeting", ConfigEntry.Plain("local"));

        project.Save(Name, updated);
        project.Save("development", new());
        project.Select(Name);

        project.Load(Name).Config["greeting"].ShouldEqual(ConfigEntry.Plain("local"));
        project.List().ShouldEqual("development", Name);
        File.ReadAllText(project.SelectionFile).Trim().ShouldEqual(Name);
        File.ReadAllBytes(workspace.IgnoreFile).ShouldEqual(ignoreContents.Concat(Encoding.UTF8.GetBytes($"{Environment.NewLine}{ProjectEnvironments.LocalIgnoreEntry}{Environment.NewLine}")));
        project.EnsureLocalIgnored().ShouldBeFalse();
        project.Delete(Name).ShouldBeTrue();
        project.List().ShouldEqual("development");
        File.Exists(project.SelectionFile).ShouldBeFalse();
    }

    [Theory(Skip = "Unix file modes are not available on Windows.", SkipUnless = nameof(SupportsUnixModes))]
    [InlineData(false)]
    [InlineData(true)]
    public void should_preserve_existing_ignore_file_permissions(bool viaSelection)
    {
        using var workspace = new given.a_project();
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        const UnixFileMode SharedMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupWrite;
        File.WriteAllText(workspace.IgnoreFile, "bin/" + Environment.NewLine);
        File.SetUnixFileMode(workspace.IgnoreFile, SharedMode);

        if (viaSelection)
        {
            workspace.Project.Select(given.a_project.Name);
        }
        else
        {
            workspace.Project.EnsureLocalIgnored();
        }

        File.GetUnixFileMode(workspace.IgnoreFile).ShouldEqual(SharedMode);
        File.ReadAllLines(workspace.IgnoreFile).ShouldEqual("bin/", ProjectEnvironments.LocalIgnoreEntry);
    }

    [Fact(Skip = "Unix file modes are not available on Windows.", SkipUnless = nameof(SupportsUnixModes))]
    public void should_publish_environment_and_selection_files_without_group_or_other_access()
    {
        using var workspace = new given.a_project();
        var project = workspace.Project;
        project.Save(given.a_project.Name, new());
        project.Select(given.a_project.Name);

        if (!OperatingSystem.IsWindows())
        {
            const UnixFileMode UserAccess = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            foreach (var path in new[] { project.PathFor(given.a_project.Name), project.SelectionFile })
            {
                (File.GetUnixFileMode(path) & ~UserAccess).ShouldEqual(UnixFileMode.None);
            }
        }
    }
}
