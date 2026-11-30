// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.for_RenameScreenplayCommand.given;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Serialization;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Cli.for_ExportScreenplayCommand;

public class when_exporting_a_model : a_model_folder
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public async Task should_emit_the_library_serialization(bool folder, bool fileOutput, bool scoped)
    {
        var applicationName = new DirectoryInfo(_root).Name;
        var app = ApplicationIdentity.Create(applicationName);
        var model = ScreenplayWorkspace.Create(app, applicationName, [Document(_rootFile), Document(_eventsFile)], SemanticIdentityCatalog.Empty(app)).Compilation.Value!.Model!;
        var scope = scoped ? new[] { "--scope", "Projects" } : [];
        var output = Path.Combine(_root, "export.json");
        string[] destination = fileOutput ? ["--output", output] : [];
        if (!folder) Write("unrelated.play", "not valid screenplay");
        if (scoped) model = ExecutableSemanticModelScope.Select(model, "Projects");

        await Run(["export", folder ? _root : _rootFile, .. scope, .. destination]);

        _exitCode.ShouldEqual(0);
        var actual = fileOutput ? await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken) : _output;
        actual.SequenceEqual(SemanticModelSerializer.Serialize(model)).ShouldBeTrue();
        if (fileOutput) _output.ShouldBeEmpty();
        File.Exists(_catalog).ShouldBeFalse();
    }

    [Fact]
    public async Task should_include_imports_above_the_entry_folder_without_selecting_unrelated_siblings()
    {
        var source = await File.ReadAllTextAsync(_rootFile, TestContext.Current.CancellationToken);
        var nested = Write("app/application.play", source.Replace("events.play", "../events.play", StringComparison.Ordinal));
        File.Delete(_rootFile);
        Write("app/unrelated.play", "not valid screenplay");
        var name = new DirectoryInfo(_root).Name;
        var app = ApplicationIdentity.Create(name);
        var expected = ScreenplayWorkspace.Create(app, name, [Document(nested), Document(_eventsFile)], SemanticIdentityCatalog.Empty(app));

        await Run("export", nested);

        _exitCode.ShouldEqual(0);
        _output.SequenceEqual(SemanticModelSerializer.Serialize(expected.Compilation.Value!.Model!)).ShouldBeTrue();
        File.Exists(_catalog).ShouldBeFalse();
    }

    WorkspaceDocument Document(string file)
    {
        var path = PortablePlayPath.Parse(Path.GetRelativePath(_root, file));
        return WorkspaceDocument.Create(ModelRootDocumentKeys.For(path), path, File.ReadAllBytes(file));
    }

    [Theory]
    [InlineData("unbound", 1)]
    [InlineData("scope", 2)]
    [InlineData("missing", 2)]
    [InlineData("stale", 2)]
    public async Task should_not_touch_the_destination_on_refusal(string reason, int expected)
    {
        var destination = Write("export.json", "original output");
        var cancellationToken = TestContext.Current.CancellationToken;
        var previous = await File.ReadAllBytesAsync(destination, cancellationToken);
        if (reason == "unbound") Write("broken.play", "not valid screenplay");
        if (reason == "stale")
        {
            Rename(EventAddress, RenamedEvent).ShouldEqual(0);
            File.Move(_eventsFile, Path.Combine(_root, "moved.play"));
        }

        var path = reason == "missing" ? "absent.play" : _root;
        var scope = reason == "scope" ? new[] { "--scope", "Unknown" } : [];
        await Run(["export", path, "-o", destination, .. scope]);

        _exitCode.ShouldEqual(expected);
        _output.ShouldBeEmpty();
        var actual = await File.ReadAllBytesAsync(destination, cancellationToken);
        actual.SequenceEqual(previous).ShouldBeTrue();
    }
}
