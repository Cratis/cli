// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.New;

namespace Cratis.Cli.for_TemplateOutputBoundary.when_creating_a_project;

[Collection(CliSpecsCollection.Name)]
public class with_an_invalid_default_name : given.a_template_invocation
{
    public static TheoryData<string, string> InvalidNames()
    {
        var cases = new TheoryData<string, string>();
        foreach (var name in new[]
        {
            "", ".", "..", "...", "   ", ".. ", "name.", "name ", "Sample/Project", @"Sample\Project",
            "<volume>", "<absolute>", "CON", "prn", "Aux", "NUL.txt", "LPT1", "COM1", "COM¹.txt", "CONIN$", "CONOUT$.txt", "CON .txt"
        })
        {
            cases.Add(name, "--force");
            cases.Add(name, "--dry-run");
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(InvalidNames))]
    async Task should_refuse_without_creating_any_output(string defaultName, string option)
    {
        if (defaultName.Equals("<absolute>", StringComparison.Ordinal))
        {
            defaultName = Path.Combine(_sandbox, "absolute");
        }
        else if (defaultName.Equals("<volume>", StringComparison.Ordinal))
        {
            defaultName = OperatingSystem.IsWindows() ? $"{Path.GetPathRoot(_sandbox)![..2]}Sample" : "C:Sample";
        }
        SetManifest(defaultName);
        var originalEntries = Directory.GetFileSystemEntries(_sandbox).Order(StringComparer.Ordinal).ToArray();

        var exitCode = await New(option);

        exitCode.ShouldEqual(NewCommand.CouldNotRun);
        Directory.EnumerateFileSystemEntries(_invocation).ShouldBeEmpty();
        Directory.GetFileSystemEntries(_sandbox).Order(StringComparer.Ordinal).ShouldEqual(originalEntries);
        ShouldLeaveOutsideUnchanged();
    }
}
