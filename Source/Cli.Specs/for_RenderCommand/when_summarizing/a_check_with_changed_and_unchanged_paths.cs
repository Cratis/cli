// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Cli.Commands.Render.Publication;

namespace Cratis.Cli.for_RenderCommand.when_summarizing;

[Collection(CliSpecsCollection.Name)]
[PerFactSpecificationLifecycle]
public class a_check_with_changed_and_unchanged_paths : given.a_check_command
{
    string _removed = null!;
    string[] _before = [];

    async Task Arrange()
    {
        await RenderFirst();
        _removed = _artifactPlan.Artifacts[0].RelativePath;
        File.Delete(ArtifactPublicationStorage.ArtifactPath(_destination, _removed));
        _before = Snapshot(_destination);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_list_only_pending_paths_and_keep_the_exit_code(bool verbose)
    {
        await Arrange();
        _settings.Output = OutputFormats.Plain;
        _settings.Summary = true;
        _settings.Verbose = verbose;

        var output = await Capture();

        output.ExitCode.ShouldEqual(ExitCodes.ChangesPending);
        output.Stdout.ShouldContain($"write: {_removed}");
        output.Stdout.ShouldContain($"1 write(s), 0 deletion(s), {_artifactPlan.Artifacts.Length - 1} unchanged");
        output.Stdout.Contains("unchanged:").ShouldBeFalse();
        output.Stdout.Contains("->").ShouldEqual(verbose);
        Snapshot(_destination).ShouldEqual(_before);
    }

    [Fact]
    public async Task should_not_change_the_default_listing_without_summary()
    {
        await Arrange();
        _settings.Output = OutputFormats.Plain;
        _settings.Verbose = true;

        var output = await Capture();

        output.ExitCode.ShouldEqual(ExitCodes.ChangesPending);
        output.Stdout.ShouldContain("unchanged:");
        output.Stdout.Contains("->").ShouldBeFalse();
    }

    [Theory]
    [InlineData(OutputFormats.Json)]
    [InlineData(OutputFormats.JsonCompact)]
    public async Task should_keep_explicit_json_with_the_summary_option(string format)
    {
        await Arrange();
        _settings.Output = format;
        _settings.Summary = true;

        var output = await Capture();

        output.ExitCode.ShouldEqual(ExitCodes.ChangesPending);
        using var json = JsonDocument.Parse(output.Stdout);
        json.RootElement.GetProperty("publication").GetProperty("changes").GetArrayLength().ShouldEqual(_artifactPlan.Artifacts.Length);
    }

    [Fact]
    public async Task should_keep_quiet_output_empty_with_the_summary_option()
    {
        await Arrange();
        _settings.Output = OutputFormats.Plain;
        _settings.Quiet = true;
        _settings.Summary = true;

        var output = await Capture();

        output.ExitCode.ShouldEqual(ExitCodes.ChangesPending);
        output.Stdout.ShouldEqual(string.Empty);
    }
}
