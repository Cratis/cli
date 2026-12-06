// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_TemplateOutputBoundary.when_creating_a_project;

[Collection(CliSpecsCollection.Name)]
public class with_an_explicit_nested_name : given.a_template_invocation
{
    const string NestedName = "src/App";
    int _exitCode;

    void Establish() => SetManifest(NestedName);

    async Task Because() => _exitCode = await New("--name", NestedName);

    [Fact] void should_succeed() => _exitCode.ShouldEqual(ExitCodes.Success);

    [Fact]
    void should_write_to_the_nested_directory() =>
        File.ReadAllText(Path.Combine(_invocation, NestedName, OutputFile)).ShouldEqual(TemplateContent);

    [Fact] void should_leave_outside_files_unchanged() => ShouldLeaveOutsideUnchanged();
}
