// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_TemplateOutputBoundary.when_creating_a_project;

[Collection(CliSpecsCollection.Name)]
public class with_a_valid_default_name : given.a_template_invocation
{
    int _exitCode;

    void Establish() => SetManifest(DefaultName);

    async Task Because() => _exitCode = await New();

    [Fact] void should_succeed() => _exitCode.ShouldEqual(ExitCodes.Success);

    [Fact]
    void should_write_to_the_named_child() =>
        File.ReadAllText(Path.Combine(_invocation, DefaultName, OutputFile)).ShouldEqual(TemplateContent);

    [Fact] void should_leave_outside_files_unchanged() => ShouldLeaveOutsideUnchanged();
}
