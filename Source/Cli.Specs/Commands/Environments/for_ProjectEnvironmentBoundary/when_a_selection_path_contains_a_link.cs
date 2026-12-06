// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Environments;

namespace Cratis.Cli.Commands.Environments.for_ProjectEnvironmentBoundary;

[Collection(CliSpecsCollection.Name)]
public class when_a_selection_path_contains_a_link
{
    public enum Operation
    {
        Read,
        Select,
        Remove
    }

    public static bool SupportsSymbolicLinks => !OperatingSystem.IsWindows();

    [Theory(Skip = "Creating symbolic links on Windows can require elevated privileges.", SkipUnless = nameof(SupportsSymbolicLinks))]
    [InlineData(Operation.Read, false)]
    [InlineData(Operation.Read, true)]
    [InlineData(Operation.Select, false)]
    [InlineData(Operation.Select, true)]
    [InlineData(Operation.Remove, false)]
    [InlineData(Operation.Remove, true)]
    public void should_refuse_without_changing_the_selection_or_environment(Operation operation, bool linkedDirectory)
    {
        using var workspace = new given.a_project();
        var project = workspace.Project;
        const string Name = given.a_project.Name;
        project.Save(Name, new());
        var outsideSelection = Path.Combine(workspace.Outside, Path.GetFileName(project.SelectionFile));
        File.WriteAllText(outsideSelection, Name);
        var localDirectory = Path.GetDirectoryName(project.SelectionFile)!;
        if (linkedDirectory)
        {
            Directory.CreateSymbolicLink(localDirectory, workspace.Outside);
        }
        else
        {
            Directory.CreateDirectory(localDirectory);
            File.CreateSymbolicLink(project.SelectionFile, outsideSelection);
        }

        var previous = Environment.GetEnvironmentVariable(ProjectEnvironments.EnvironmentVariable);
        Environment.SetEnvironmentVariable(ProjectEnvironments.EnvironmentVariable, null);
        try
        {
            Action act = operation switch
            {
                Operation.Read => () => project.Resolve(null),
                Operation.Select => () => project.Select(Name),
                Operation.Remove => () => project.Delete(Name),
                _ => throw new ArgumentOutOfRangeException(nameof(operation))
            };

            Catch.Exception(act).ShouldBeOfExactType<EnvironmentException>();
            File.ReadAllText(outsideSelection).ShouldEqual(Name);
            project.Exists(Name).ShouldBeTrue();
            File.Exists(workspace.IgnoreFile).ShouldBeFalse();
        }
        finally
        {
            Environment.SetEnvironmentVariable(ProjectEnvironments.EnvironmentVariable, previous);
        }
    }
}
