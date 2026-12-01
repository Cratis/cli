// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Environments;

namespace Cratis.Cli.Commands.Environments.for_ProjectEnvironmentBoundary;

public class when_the_ignore_file_is_linked
{
    public static bool SupportsSymbolicLinks => !OperatingSystem.IsWindows();

    [Theory(Skip = "Creating symbolic links on Windows can require elevated privileges.", SkipUnless = nameof(SupportsSymbolicLinks))]
    [InlineData(false)]
    [InlineData(true)]
    public void should_refuse_without_changing_the_ignore_file_or_selection(bool viaSelection)
    {
        using var workspace = new given.a_project();
        File.CreateSymbolicLink(workspace.IgnoreFile, workspace.OutsideFile);
        Action act = viaSelection
            ? () => workspace.Project.Select(given.a_project.Name)
            : () => workspace.Project.EnsureLocalIgnored();

        Catch.Exception(act).ShouldBeOfExactType<EnvironmentException>();
        File.ReadAllText(workspace.OutsideFile).ShouldEqual(given.a_project.Sentinel);
        File.Exists(workspace.Project.SelectionFile).ShouldBeFalse();
    }
}
