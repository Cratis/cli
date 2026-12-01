// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Environments;

namespace Cratis.Cli.Commands.Environments.for_ProjectEnvironmentBoundary;

public class when_discovering_a_project_with_a_dangling_marker
{
    public static bool SupportsSymbolicLinks => !OperatingSystem.IsWindows();

    [Fact(Skip = "Creating symbolic links on Windows can require elevated privileges.", SkipUnless = nameof(SupportsSymbolicLinks))]
    public void should_refuse_instead_of_using_an_enclosing_store()
    {
        using var workspace = new given.a_project();
        var enclosing = ProjectEnvironments.ForProject(Path.GetDirectoryName(workspace.Root)!);
        enclosing.Save(given.a_project.Name, new());
        Directory.CreateSymbolicLink(Path.Combine(workspace.Root, ".cratis"), Path.Combine(workspace.Root, "missing"));

        var discovered = ProjectEnvironments.Discover(workspace.Root);

        Catch.Exception(() => discovered.Load(given.a_project.Name)).ShouldBeOfExactType<EnvironmentException>();
    }
}
