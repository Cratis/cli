// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.New;

namespace Cratis.Cli.for_TemplateOutputBoundary.when_creating_a_project;

[Collection(CliSpecsCollection.Name)]
public class with_a_linked_inferred_directory : given.a_template_invocation
{
    public static bool SupportsSymbolicLinks => !OperatingSystem.IsWindows();

    [Theory(Skip = "Creating directory symbolic links on Windows can require elevated privileges.", SkipUnless = nameof(SupportsSymbolicLinks))]
    [InlineData(".")]
    [InlineData("../outside")]
    [InlineData("existing/" + DefaultName)]
    [InlineData("existing/DifferentName")]
    async Task should_refuse_without_changing_the_link_target(string relativeTarget)
    {
        SetManifest(DefaultName);
        var destination = Path.GetFullPath(Path.Combine(_invocation, relativeTarget));
        Directory.CreateDirectory(destination);
        var sentinel = Path.Combine(destination, OutputFile);
        var cancellationToken = TestContext.Current.CancellationToken;
        if (!File.Exists(sentinel)) await File.WriteAllTextAsync(sentinel, "Original content", cancellationToken);
        var originalContent = await File.ReadAllTextAsync(sentinel, cancellationToken);
        Directory.CreateSymbolicLink(Path.Combine(_invocation, DefaultName), destination);
        var originalInvocationEntries = Directory.GetFileSystemEntries(_invocation).Order(StringComparer.Ordinal).ToArray();
        var originalDestinationEntries = Directory.GetFileSystemEntries(destination).Order(StringComparer.Ordinal).ToArray();

        var exitCode = await New("--force");

        exitCode.ShouldEqual(NewCommand.CouldNotRun);
        Directory.GetFileSystemEntries(_invocation).Order(StringComparer.Ordinal).ShouldEqual(originalInvocationEntries);
        Directory.GetFileSystemEntries(destination).Order(StringComparer.Ordinal).ShouldEqual(originalDestinationEntries);
        (await File.ReadAllTextAsync(sentinel, cancellationToken)).ShouldEqual(originalContent);
        ShouldLeaveOutsideUnchanged();
    }
}
