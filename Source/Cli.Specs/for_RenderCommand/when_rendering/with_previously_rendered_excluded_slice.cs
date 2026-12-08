// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Fixture = Cratis.Cli.for_ScreenplayPlanning.when_carrying_semantic_exclusions.given.an_excluded_slice;

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
public class with_previously_rendered_excluded_slice : given.a_check_command
{
    const string Closing = "    slice StateChange CloseProject\n      command CloseProject\n        projectId Uuid identifier\n        produces ProjectClosed\n          for projectId\n      event ProjectClosed\n";
    const string Unsupported = "      readmodel RemovedView\n        id String\n      query Scoped => RemovedView[]\n        scoped to identity\n";

    string[] _removedFiles = [];
    (int ExitCode, string Stdout, string Stderr) _output;

    async Task Establish()
    {
        await File.WriteAllTextAsync(_document, Fixture.HealthySource + Closing, TestContext.Current.CancellationToken);
        _settings.Path = _document;
        _settings.Name = "Projects";
        _settings.Check = false;
        _command = new RenderCommand();
        (await Capture()).ExitCode.ShouldEqual(ExitCodes.Success);
        _removedFiles = Directory.GetFiles(_destination, "CloseProject.cs", SearchOption.AllDirectories);
        _removedFiles.ShouldNotBeEmpty();
        await File.WriteAllTextAsync(_document, Fixture.HealthySource + Closing + Unsupported, TestContext.Current.CancellationToken);
    }

    async Task Because() => _output = await Capture();

    [Fact] void should_succeed() => _output.ExitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_keep_the_files_rendered_before() => _removedFiles.All(File.Exists).ShouldBeTrue();
    [Fact] void should_keep_them_in_the_manifest() => _removedFiles.All(file =>
        File.ReadAllText(Path.Combine(_destination, ".cratis-render.json")).Contains(Path.GetRelativePath(_destination, file).Replace('\\', '/'), StringComparison.Ordinal)).ShouldBeTrue();
}
