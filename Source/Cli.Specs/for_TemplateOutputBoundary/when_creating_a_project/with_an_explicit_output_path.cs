// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_TemplateOutputBoundary.when_creating_a_project;

[Collection(CliSpecsCollection.Name)]
public class with_an_explicit_output_path : given.a_template_invocation
{
    string _output;
    int _exitCode;

    void Establish()
    {
        _output = Path.Combine(_sandbox, "explicit");
        SetManifest(".");
    }

    async Task Because() => _exitCode = await New("--output", _output);

    [Fact] void should_succeed() => _exitCode.ShouldEqual(ExitCodes.Success);

    [Fact]
    void should_write_to_the_explicit_path() => File.ReadAllText(Path.Combine(_output, OutputFile)).ShouldEqual(TemplateContent);

    [Fact] void should_not_write_to_the_invocation_directory() => Directory.EnumerateFileSystemEntries(_invocation).ShouldBeEmpty();

    [Fact] void should_leave_unrelated_files_unchanged() => ShouldLeaveOutsideUnchanged();
}
