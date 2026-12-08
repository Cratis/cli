// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Fixture = Cratis.Cli.for_ScreenplayPlanning.when_carrying_semantic_exclusions.given.an_excluded_slice;

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
public class with_a_deleted_sibling_of_an_excluded_slice : given.a_check_command
{
    const string Closing = "    slice StateChange CloseProject\n      command CloseProject\n        projectId Uuid identifier\n        produces ProjectClosed\n          for projectId\n      event ProjectClosed\n";
    const string ClosingNow = "    slice StateChange CloseProjectNow\n      command CloseProjectNow\n        projectId Uuid identifier\n        produces ProjectClosedNow\n          for projectId\n      event ProjectClosedNow\n";
    const string Unsupported = "      readmodel RemovedView\n        id String\n      query Scoped => RemovedView[]\n        scoped to identity\n";

    (int ExitCode, string Stdout, string Stderr) _output;

    async Task Establish()
    {
        await File.WriteAllTextAsync(_document, Fixture.HealthySource + Closing + ClosingNow, TestContext.Current.CancellationToken);
        _settings.Path = _document;
        _settings.Name = "Projects";
        _settings.Check = false;
        _command = new RenderCommand();
        (await Capture()).ExitCode.ShouldEqual(ExitCodes.Success);
        File.Exists(SiblingFile).ShouldBeTrue();
        await File.WriteAllTextAsync(_document, Fixture.HealthySource + Closing + Unsupported, TestContext.Current.CancellationToken);
    }

    string SiblingFile => Path.Combine(_destination, "Projects", "Registration", "CloseProjectNow", "CloseProjectNow.cs");

    string ExcludedFile => Path.Combine(_destination, "Projects", "Registration", "CloseProject", "CloseProject.cs");

    async Task Because() => _output = await Capture();

    [Fact] void should_succeed() => _output.ExitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_keep_the_files_of_the_excluded_slice() => File.Exists(ExcludedFile).ShouldBeTrue();
    [Fact] void should_remove_the_files_of_the_deleted_sibling_with_the_same_name_prefix() => File.Exists(SiblingFile).ShouldBeFalse();
}
