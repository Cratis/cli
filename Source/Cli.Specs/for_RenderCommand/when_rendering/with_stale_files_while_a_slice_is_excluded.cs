// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Fixture = Cratis.Cli.for_ScreenplayPlanning.when_carrying_semantic_exclusions.given.an_excluded_slice;

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
[PerFactSpecificationLifecycle]
public class with_stale_files_while_a_slice_is_excluded : given.a_check_command
{
    const string Closing = "    slice StateChange CloseProject\n      command CloseProject\n        projectId Uuid identifier\n        produces ProjectClosed\n          for projectId\n      event ProjectClosed\n";
    const string Dropping = "    slice StateChange DropProject\n      command DropProject\n        projectId Uuid identifier\n        produces ProjectDropped\n          for projectId\n      event ProjectDropped\n";
    const string Unsupported = "      readmodel RemovedView\n        id String\n      query Scoped => RemovedView[]\n        scoped to identity\n";

    (int ExitCode, string Stdout, string Stderr) _output;

    async Task Establish()
    {
        await File.WriteAllTextAsync(_document, Fixture.HealthySource + Closing + Dropping, TestContext.Current.CancellationToken);
        _settings.Path = _document;
        _settings.Name = "Projects";
        _settings.Check = false;
        _command = new RenderCommand();
        (await Capture()).ExitCode.ShouldEqual(ExitCodes.Success);
        File.Exists(DeletedFile).ShouldBeTrue();
        File.Exists(ExcludedFile).ShouldBeTrue();
        await File.WriteAllTextAsync(_document, Fixture.HealthySource + Closing + Unsupported, TestContext.Current.CancellationToken);
    }

    string DeletedFile => Path.Combine(_destination, "Projects", "Registration", "DropProject", "DropProject.cs");

    string ExcludedFile => Path.Combine(_destination, "Projects", "Registration", "CloseProject", "CloseProject.cs");

    string Manifest => File.ReadAllText(Path.Combine(_destination, ".cratis-render.json"));

    async Task Because() => _output = await Capture();

    [Fact] void should_succeed() => _output.ExitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_keep_the_file_of_the_excluded_slice() => File.Exists(ExcludedFile).ShouldBeTrue();
    [Fact] void should_keep_the_file_of_the_deleted_slice() => File.Exists(DeletedFile).ShouldBeTrue();
    [Fact] void should_keep_both_files_in_the_manifest() => (Manifest.Contains("CloseProject/CloseProject.cs", StringComparison.Ordinal) && Manifest.Contains("DropProject/DropProject.cs", StringComparison.Ordinal)).ShouldBeTrue();
    [Fact] async Task should_remove_the_deleted_slice_file_once_the_slice_is_fixed()
    {
        await File.WriteAllTextAsync(_document, Fixture.HealthySource + Closing, TestContext.Current.CancellationToken);
        (await Capture()).ExitCode.ShouldEqual(ExitCodes.Success);
        File.Exists(DeletedFile).ShouldBeFalse();
        File.Exists(ExcludedFile).ShouldBeTrue();
    }
}
