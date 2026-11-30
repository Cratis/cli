// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.New;

namespace Cratis.Cli.for_TemplateOutputBoundary.when_creating_a_project;

[Collection(CliSpecsCollection.Name)]
public class with_an_inferred_directory_linked_outside : given.a_template_invocation
{
    string _link;
    int _exitCode;

    public static bool SupportsSymbolicLinks => !OperatingSystem.IsWindows();

    void Establish()
    {
        if (!SupportsSymbolicLinks) return;
        SetManifest(DefaultName);
        _link = Path.Combine(_invocation, DefaultName);
        Directory.CreateSymbolicLink(_link, _outside);
    }

    async Task Because()
    {
        if (SupportsSymbolicLinks) _exitCode = await New("--force");
    }

    [Fact(Skip = "Creating directory symbolic links on Windows can require elevated privileges.", SkipUnless = nameof(SupportsSymbolicLinks))]
    void should_refuse_without_creating_any_output()
    {
        _exitCode.ShouldEqual(NewCommand.CouldNotRun);
        Directory.EnumerateFileSystemEntries(_invocation).ShouldEqual([_link]);
        ShouldLeaveOutsideUnchanged();
    }
}
