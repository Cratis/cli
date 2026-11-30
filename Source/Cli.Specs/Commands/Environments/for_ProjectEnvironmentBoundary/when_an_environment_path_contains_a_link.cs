// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Environments;

namespace Cratis.Cli.Commands.Environments.for_ProjectEnvironmentBoundary;

public class when_an_environment_path_contains_a_link
{
    public enum Operation
    {
        Load,
        Save,
        List,
        Remove,
        Select
    }

    public enum Location
    {
        Store,
        Parent,
        Leaf,
        DanglingLeaf
    }

    public static bool SupportsSymbolicLinks => !OperatingSystem.IsWindows();
    public static bool SupportsJunctions => OperatingSystem.IsWindows();

    public static TheoryData<Operation, Location> SymbolicLinks => Cases(Enum.GetValues<Location>());
    public static TheoryData<Operation, Location> Junctions => Cases([Location.Store, Location.Parent, Location.Leaf]);

    [Theory(Skip = "Creating symbolic links on Windows can require elevated privileges.", SkipUnless = nameof(SupportsSymbolicLinks))]
    [MemberData(nameof(SymbolicLinks))]
    public void should_refuse_a_symbolic_link_without_changing_its_target(Operation operation, Location location)
    {
        using var workspace = new given.a_project();
        var path = PrepareLink(workspace, location);
        switch (location)
        {
            case Location.Leaf:
                File.CreateSymbolicLink(path, workspace.OutsideFile);
                break;
            case Location.DanglingLeaf:
                File.CreateSymbolicLink(path, Path.Combine(workspace.OutsideStore, "missing.yaml"));
                break;
            default:
                Directory.CreateSymbolicLink(path, DirectoryTarget(workspace, location));
                break;
        }

        RefuseOperation(workspace, operation);
        File.Exists(Path.Combine(workspace.OutsideStore, "missing.yaml")).ShouldBeFalse();
    }

    [Theory(Skip = "Directory junctions require Windows.", SkipUnless = nameof(SupportsJunctions))]
    [MemberData(nameof(Junctions))]
    public async Task should_refuse_a_junction_without_changing_its_target(Operation operation, Location location)
    {
        using var workspace = new given.a_project();
        var link = PrepareLink(workspace, location);
        var target = DirectoryTarget(workspace, location);
        var start = new ProcessStartInfo("cmd.exe", "/d /v:off /c mklink /j \"%CRATIS_SPEC_LINK%\" \"%CRATIS_SPEC_TARGET%\"") { UseShellExecute = false };
        start.Environment["CRATIS_SPEC_LINK"] = link;
        start.Environment["CRATIS_SPEC_TARGET"] = target;
        using var process = Process.Start(start)!;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        await process.WaitForExitAsync(deadline.Token);
        process.ExitCode.ShouldEqual(0);

        RefuseOperation(workspace, operation);
    }

    static TheoryData<Operation, Location> Cases(Location[] locations)
    {
        var cases = new TheoryData<Operation, Location>();
        foreach (var operation in Enum.GetValues<Operation>())
        {
            foreach (var location in locations)
            {
                cases.Add(operation, location);
            }
        }

        return cases;
    }

    static string PrepareLink(given.a_project workspace, Location location)
    {
        var path = location switch
        {
            Location.Parent => Path.Combine(workspace.Root, ".cratis"),
            Location.Store => workspace.Project.EnvironmentsDirectory,
            _ => workspace.Project.PathFor(given.a_project.Name)
        };
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }

    static string DirectoryTarget(given.a_project workspace, Location location) => location == Location.Parent ? workspace.Outside : workspace.OutsideStore;

    static void RefuseOperation(given.a_project workspace, Operation operation)
    {
        var project = workspace.Project;
        const string Name = given.a_project.Name;
        Action act = operation switch
        {
            Operation.Load => () => project.Load(Name),
            Operation.Save => () => project.Save(Name, new()),
            Operation.List => () => project.List(),
            Operation.Remove => () => project.Delete(Name),
            Operation.Select => () => project.Select(Name),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };

        Catch.Exception(act).ShouldBeOfExactType<EnvironmentException>();
        File.ReadAllText(workspace.OutsideFile).ShouldEqual(given.a_project.Sentinel);
        File.Exists(project.SelectionFile).ShouldBeFalse();
        File.Exists(workspace.IgnoreFile).ShouldBeFalse();
    }
}
