// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_TemplateOutputBoundary.when_creating_a_project;

[Collection(CliSpecsCollection.Name)]
public class with_an_explicit_name_selecting_a_sibling : given.a_template_invocation
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_write_to_the_named_sibling(bool absolute)
    {
        SetManifest(DefaultName);
        var sibling = Path.Combine(_sandbox, "Sibling");
        var name = absolute ? sibling : "../Sibling";

        var exitCode = await New("--name", name);

        exitCode.ShouldEqual(ExitCodes.Success);
        var content = await File.ReadAllTextAsync(Path.Combine(sibling, OutputFile), TestContext.Current.CancellationToken);
        content.ShouldEqual(TemplateContent);
        Directory.EnumerateFileSystemEntries(_invocation).ShouldBeEmpty();
        ShouldLeaveOutsideUnchanged();
    }
}
