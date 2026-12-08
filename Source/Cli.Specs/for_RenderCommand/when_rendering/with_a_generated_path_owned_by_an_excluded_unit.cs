// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Fixture = Cratis.Cli.for_ScreenplayPlanning.when_carrying_semantic_exclusions.given.an_excluded_slice;

namespace Cratis.Cli.for_RenderCommand.when_rendering;

[Collection(CliSpecsCollection.Name)]
public class with_a_generated_path_owned_by_an_excluded_unit : given.a_check_command
{
    const string Reports = "    feature Reports\n      slice StateChange Close\n        command Close\n          projectId Uuid identifier\n          produces Closed\n            for projectId\n        event Closed\n";
    const string Excluded = "    slice StateView Reports\n      readmodel RemovedView\n        id String\n      query Scoped => RemovedView[]\n        scoped to identity\n";

    string _before = null!;
    (int ExitCode, string Stdout, string Stderr) _output;

    async Task Establish()
    {
        await File.WriteAllTextAsync(_document, Fixture.HealthySource + Reports, TestContext.Current.CancellationToken);
        _settings.Path = _document;
        _settings.Name = "Projects";
        _settings.Check = false;
        _command = new RenderCommand();
        (await Capture()).ExitCode.ShouldEqual(ExitCodes.Success);

        // The file was kept for a unit that no longer exists in the model, as an earlier render of an excluded slice would leave it.
        var manifestPath = Path.Combine(_destination, ".cratis-render.json");
        var manifest = JsonNode.Parse(await File.ReadAllTextAsync(manifestPath, TestContext.Current.CancellationToken))!;
        var entry = manifest["artifacts"]!.AsArray().Single(artifact => artifact!["path"]!.GetValue<string>().EndsWith("Reports/Close/Close.cs", StringComparison.Ordinal))!;
        entry["owners"] = new JsonArray(new JsonArray($"sem1:{new string('a', 64)}"));
        await File.WriteAllTextAsync(manifestPath, manifest.ToJsonString(), TestContext.Current.CancellationToken);
        _before = await File.ReadAllTextAsync(Path.Combine(_destination, "Projects", "Registration", "Reports", "Close", "Close.cs"), TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(_document, Fixture.HealthySource + Reports + Excluded, TestContext.Current.CancellationToken);
    }

    async Task Because() => _output = await Capture();

    [Fact] void should_refuse_the_collision() => (_output.Stdout + _output.Stderr).ShouldContain("CLI-RENDER-040");
    [Fact] void should_not_succeed() => _output.ExitCode.ShouldNotEqual(ExitCodes.Success);
    [Fact] void should_leave_the_kept_file_untouched() => File.ReadAllText(Path.Combine(_destination, "Projects", "Registration", "Reports", "Close", "Close.cs")).ShouldEqual(_before);
}
