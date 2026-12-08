// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_CreatedProjectAiUpdate.given;

[Collection(CliSpecsCollection.Name)]
public class a_repository_with_an_ai_install : Specification
{
    protected string _repository = null!;
    protected string _project = null!;
    protected string _rendered = null!;
    string? _previous;

    void Establish()
    {
        _previous = Environment.CurrentDirectory;
        _repository = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "cratis-specs-aiupdate", Guid.NewGuid().ToString("N"))).FullName;
        Directory.CreateDirectory(Path.Combine(_repository, ".cratis"));
        File.WriteAllText(Path.Combine(_repository, ".cratis", "ai.json"), "{\"harnesses\":[\"pi\"],\"profiles\":[\"cratis/documentation\"],\"languages\":[]}");
        _project = Directory.CreateDirectory(Path.Combine(_repository, "App")).FullName;
        Directory.CreateDirectory(Path.Combine(_project, ".cratis"));
        _rendered = Path.Combine(_project, ".cratis", "ai.json");
        File.WriteAllText(_rendered, "{\"harnesses\":[\"pi\",\"claude\"],\"profiles\":[\"cratis/documentation\",\"cratis/application\"],\"languages\":[]}");
    }

    void Destroy()
    {
        Environment.CurrentDirectory = _previous!;
        Directory.Delete(_repository, true);
    }
}
