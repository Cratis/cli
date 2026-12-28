// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;
using Cratis.Arc.Screenplay.Embedded.Generation;
using Cratis.Arc.Screenplay.Embedded.Hosting.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Spectre.Console;

namespace Cratis.Cli.for_ViewDocuments;

[Collection(CliSpecsCollection.Name)]
public class when_serving_embedded_documents : Specification
{
    const string ProjectName = "Library";

    readonly Uri _address = new("http://localhost:5000");
    ProjectOutput _project;
    DirectoryInfo _directory;
    StringWriter _output;
    TextWriter _previousOutput;
    IAnsiConsole _previousConsole;

    void Establish()
    {
        _directory = Directory.CreateTempSubdirectory();
        _project = new(ProjectName, ProjectName, "net11.0", Path.Combine(_directory.FullName, "Library.dll"));
        EmitLibrary();
        _output = new StringWriter();
        _previousOutput = Console.Out;
        _previousConsole = AnsiConsole.Console;
        Console.SetOut(_output);
        AnsiConsole.Console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(_output) });
        AnsiConsole.Console.Profile.Width = 1000;
    }

    void Destroy()
    {
        AnsiConsole.Console = _previousConsole;
        Console.SetOut(_previousOutput);
        _output.Dispose();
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

    async Task<(string Table, JsonElement Json)> Render(string? markedValues)
    {
        var settings = new ViewSettings { MarkedScenarioValues = markedValues };
        using var documents = await ViewDocuments.For("Library.csproj", _project, (settings.FromSource, settings.MarkedValues), CancellationToken.None);
        documents.Origin.ShouldEqual(ViewOrigin.Embedded);
        ViewOutput.WriteDiagnostics(OutputFormats.Table, documents.Diagnostics);
        var table = _output.ToString();
        _output.GetStringBuilder().Clear();
        ViewOutput.WriteServing(OutputFormats.Json, _address, documents, EventModelCatalog.For(documents.Resources));
        using var json = JsonDocument.Parse(_output.ToString());
        return (table, json.RootElement.Clone());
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
}
