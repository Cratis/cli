// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;
using Cratis.Arc.Screenplay;
using Cratis.Arc.Screenplay.Embedded.Generation;
using Cratis.Arc.Screenplay.Embedded.Hosting.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Spectre.Console;

namespace Cratis.Cli.for_ViewDocuments;

[Collection(CliSpecsCollection.Name)]
[PerFactSpecificationLifecycle]
public class when_serving_embedded_documents : Specification
{
    const string ProjectName = "Library";

    readonly Uri _address = new("http://localhost:5000");
    ProjectOutput _project;
    DirectoryInfo _directory;
    StringWriter _output;
    StringWriter _error;
    TextWriter _previousOutput;
    TextWriter _previousError;
    IAnsiConsole _previousConsole;

    void Establish()
    {
        _directory = Directory.CreateTempSubdirectory();
        _project = new(ProjectName, ProjectName, "net11.0", Path.Combine(_directory.FullName, "Library.dll"));
        EmitLibrary();
        _output = new StringWriter();
        _error = new StringWriter();
        _previousOutput = Console.Out;
        _previousError = Console.Error;
        _previousConsole = AnsiConsole.Console;
        Console.SetOut(_output);
        Console.SetError(_error);
        AnsiConsole.Console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(_output) });
        AnsiConsole.Console.Profile.Width = 1000;
    }

    void Destroy()
    {
        AnsiConsole.Console = _previousConsole;
        Console.SetOut(_previousOutput);
        Console.SetError(_previousError);
        _output.Dispose();
        _error.Dispose();
        _directory.Delete(recursive: true);
    }

    [Fact]
    async Task should_warn_in_table_and_json_when_the_option_was_not_applied()
    {
        var (table, json) = await Render("leave-out");

        var warning = json.GetProperty("diagnostics").EnumerateArray().Single();
        warning.GetProperty("isError").GetBoolean().ShouldBeFalse();
        var message = warning.GetProperty("message").GetString();
        message.ShouldContain("--marked-scenario-values");
        message.ShouldContain("embedded at build time");
        message.ShouldContain("--from-source");
        table.ShouldContain(message);
    }

    [Fact]
    async Task should_not_warn_when_the_option_was_not_supplied()
    {
        var (table, json) = await Render(null);

        table.ShouldBeEmpty();
        json.TryGetProperty("diagnostics", out _).ShouldBeFalse();
    }

    [Fact]
    async Task should_warn_on_standard_error_in_quiet_mode_without_writing_to_standard_output()
    {
        using var documents = await FindEmbeddedDocuments("leave-out");
        ViewOutput.WriteDiagnostics(OutputFormats.Quiet, documents.Diagnostics);
        ViewOutput.WriteServing(OutputFormats.Quiet, _address, documents, EventModelCatalog.For(documents.Resources));

        _output.ToString().ShouldBeEmpty();
        using var json = JsonDocument.Parse(_error.ToString());
        var warning = json.RootElement.GetProperty("diagnostics").EnumerateArray().Single();
        warning.GetProperty("code").GetString().ShouldEqual("CLI0014");
        warning.GetProperty("severity").GetString().ShouldEqual("warning");
        warning.GetProperty("message").GetString().ShouldContain("--from-source");
    }

    [Fact]
    async Task should_parse_the_marked_scenario_values_option_into_view_settings()
    {
        var app = new CommandApp<Probe>();
        (await app.RunAsync(["--marked-scenario-values", "leave-out"], TestContext.Current.CancellationToken)).ShouldEqual(ExitCodes.Success);
    }

    async Task<(string Table, JsonElement Json)> Render(string? markedValues)
    {
        using var documents = await FindEmbeddedDocuments(markedValues);
        ViewOutput.WriteDiagnostics(OutputFormats.Table, documents.Diagnostics);
        var table = _output.ToString();
        _output.GetStringBuilder().Clear();
        ViewOutput.WriteServing(OutputFormats.Json, _address, documents, EventModelCatalog.For(documents.Resources));
        using var json = JsonDocument.Parse(_output.ToString());
        return (table, json.RootElement.Clone());
    }

    async Task<ViewDocuments> FindEmbeddedDocuments(string? markedValues)
    {
        var settings = new ViewSettings { MarkedScenarioValues = markedValues };
        var documents = await ViewDocuments.For("Library.csproj", _project, (settings.FromSource, settings.MarkedValues), CancellationToken.None);
        documents.Origin.ShouldEqual(ViewOrigin.Embedded);
        return documents;
    }

    void EmitLibrary()
    {
        var resourceName = EmbeddedResourceNames.ForDocument(ProjectName);
        var catalog = new EmbeddedDocumentCatalog([new EmbeddedDocument(ProjectName, ProjectName, ProjectName, EmbeddedDocumentKind.Assembly, null, resourceName)]);
        var compilation = CSharpCompilation.Create(
            ProjectName,
            references: [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = File.Create(_project.TargetPath);
        compilation.Emit(stream, manifestResources:
        [
            Resource(EmbeddedResourceNames.Catalog, catalog.Serialize()),
            Resource(resourceName, "domain Library\n")
        ]).Success.ShouldBeTrue();
    }

    static ResourceDescription Resource(string name, string content) => new(name, () => new MemoryStream(Encoding.UTF8.GetBytes(content)), isPublic: true);

    public sealed class Probe : Command<ViewSettings>
    {
        public override int Execute(CommandContext context, ViewSettings settings, CancellationToken cancellationToken)
        {
            settings.MarkedValues.ShouldEqual(MarkedScenarioValues.LeaveOut);
            return ExitCodes.Success;
        }
    }
}
