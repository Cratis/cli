// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.New;

namespace Cratis.Cli.for_TemplateOutputBoundary.when_creating_a_project;

[Collection(CliSpecsCollection.Name)]
public class with_a_target_in_a_case_distinct_sibling : given.a_template_invocation
{
    string _output;
    bool _caseSensitive;
    int _exitCode;

    void Establish()
    {
        _output = Path.Combine(_sandbox, "Outside");
        _caseSensitive = !Directory.Exists(_output);
        if (!_caseSensitive) return;

        Directory.CreateDirectory(_output);
        SetManifest(DefaultName, "../outside");
    }

    async Task Because()
    {
        if (_caseSensitive) _exitCode = await New("--output", _output);
    }

    [Fact]
    void should_refuse_without_creating_any_output()
    {
        Assert.SkipUnless(_caseSensitive, "Requires a case-sensitive file system.");
        _exitCode.ShouldEqual(NewCommand.CouldNotRun);
        Directory.EnumerateFileSystemEntries(_output).ShouldBeEmpty();
        Directory.EnumerateFileSystemEntries(_invocation).ShouldBeEmpty();
        ShouldLeaveOutsideUnchanged();
    }
}
